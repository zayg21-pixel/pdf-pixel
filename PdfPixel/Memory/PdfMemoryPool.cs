using System;
using System.Collections.Generic;

namespace PdfPixel.Memory;

/// <summary>
/// Memory kept for reuse across every category it is rented for, with the bytes each category holds counted. Safe to use
/// from several threads.
/// </summary>
public sealed class PdfMemoryPool
{
    /// <summary>
    /// Default of the category count.
    /// </summary>
    public const int DefaultCategoryCount = 128;

    /// <summary>
    /// Default of the segment length, 4 megabytes.
    /// </summary>
    public const int DefaultSegmentLength = 4 * 1024 * 1024;

    /// <summary>
    /// Default of the smallest block length, 256 bytes.
    /// </summary>
    public const int DefaultSmallestBlockLength = 256;

    private readonly object _locker = new();
    private readonly List<PdfMemoryArray> _arrays = [];
    private readonly long[] _categorySizes;
    private readonly PdfMemoryArray _emptyArray;

    /// <summary>
    /// Initializes an empty pool counting <paramref name="categoryCount"/> categories, numbered from 0.
    /// </summary>
    /// <param name="categoryCount">The number of categories.</param>
    /// <param name="segmentLength">
    /// The bytes of each segment the pool allocates, a power of two; a longer block takes whole consecutive segments.
    /// </param>
    /// <param name="smallestBlockLength">The fewest bytes a block holds, a power of two up to the segment length.</param>
    public PdfMemoryPool(int categoryCount = DefaultCategoryCount, int segmentLength = DefaultSegmentLength, int smallestBlockLength = DefaultSmallestBlockLength)
    {
        if (categoryCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(categoryCount));
        }

        if (!IsPowerOfTwo(segmentLength))
        {
            throw new ArgumentOutOfRangeException(nameof(segmentLength));
        }

        if (!IsPowerOfTwo(smallestBlockLength) || smallestBlockLength > segmentLength)
        {
            throw new ArgumentOutOfRangeException(nameof(smallestBlockLength));
        }

        _categorySizes = new long[categoryCount];
        SegmentLength = segmentLength;
        SegmentOrder = GetPowerOfTwoOrder(segmentLength);
        SmallestOrder = GetPowerOfTwoOrder(smallestBlockLength);
        _emptyArray = new PdfMemoryArray(this, segmentCount: 0);
    }

    /// <summary>
    /// Gets the bytes held now by each category's blocks, indexed by category.
    /// </summary>
    public ReadOnlySpan<long> CategorySizes => _categorySizes;

    internal int SegmentLength { get; }

    internal int SegmentOrder { get; }

    internal int SmallestOrder { get; }

    /// <summary>
    /// Returns a block of <paramref name="length"/> bytes for <paramref name="category"/>, returned to the pool when
    /// disposed; its bytes are undefined.
    /// </summary>
    /// <param name="length">The number of bytes.</param>
    /// <param name="category">The category the block's bytes are counted in.</param>
    public PdfMemoryBlock Rent(int length, int category = 0)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        if (category < 0 || category >= _categorySizes.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }

        if (length == 0)
        {
            return new PdfMemoryBlock(_emptyArray, offset: 0, length: 0, size: 0, category, generation: 0);
        }

        lock (_locker)
        {
            if (length > SegmentLength)
            {
                var segmentCount = (int)(((long)length + SegmentLength - 1) / SegmentLength);

                return RentSegments(segmentCount, length, category);
            }
            else
            {
                return RentPiece(GetPieceOrder(length), length, category);
            }
        }
    }

    /// <summary>
    /// Takes back the block at <paramref name="offset"/> in <paramref name="array"/>, unless it was already returned.
    /// </summary>
    internal void Release(PdfMemoryArray array, int offset, int size, int category, int generation)
    {
        if (size == 0)
        {
            return;
        }

        lock (_locker)
        {
            if (!array.AdvanceGeneration(offset, generation))
            {
                return;
            }

            if (size > SegmentLength)
            {
                array.ReleaseSegments(offset / SegmentLength, size / SegmentLength);
            }
            else
            {
                array.Segments[offset / SegmentLength].Free(offset, GetPowerOfTwoOrder(size));
            }

            _categorySizes[category] -= size;
        }
    }

    /// <summary>
    /// Takes a piece of 2^<paramref name="order"/> bytes: the best fit in a partly used segment, else a free segment,
    /// else a new array of one segment.
    /// </summary>
    private PdfMemoryBlock RentPiece(int order, int length, int category)
    {
        PdfMemoryArray? bestArray = null;
        PdfMemorySegment? bestSegment = null;
        int bestOrder = int.MaxValue;
        PdfMemoryArray? freeArray = null;
        PdfMemorySegment? freeSegment = null;

        foreach (PdfMemoryArray array in _arrays)
        {
            foreach (PdfMemorySegment segment in array.Segments)
            {
                if (segment.UsedBytes == 0)
                {
                    if (freeSegment == null)
                    {
                        freeArray = array;
                        freeSegment = segment;
                    }
                }
                else
                {
                    int? freeOrder = segment.FindFreeOrder(order);

                    if (freeOrder != null && freeOrder.Value < bestOrder)
                    {
                        bestArray = array;
                        bestSegment = segment;
                        bestOrder = freeOrder.Value;
                    }
                }
            }
        }

        if (bestArray == null || bestSegment == null)
        {
            bestArray = freeArray;
            bestSegment = freeSegment;
        }

        if (bestArray == null || bestSegment == null)
        {
            bestArray = AddArray(segmentCount: 1);
            bestSegment = bestArray.Segments[0];
        }

        return CreateBlock(bestArray, bestSegment.Allocate(order), length, 1 << order, category);
    }

    /// <summary>
    /// Takes the first run of <paramref name="segmentCount"/> free consecutive segments, else a new array of that many.
    /// </summary>
    private PdfMemoryBlock RentSegments(int segmentCount, int length, int category)
    {
        PdfMemoryArray? foundArray = null;
        int firstSegment = 0;

        foreach (PdfMemoryArray array in _arrays)
        {
            int? found = array.FindFreeSegments(segmentCount);

            if (found != null)
            {
                foundArray = array;
                firstSegment = found.Value;
                break;
            }
        }

        if (foundArray == null)
        {
            foundArray = AddArray(segmentCount);
        }

        foundArray.TakeSegments(firstSegment, segmentCount);

        return CreateBlock(foundArray, firstSegment * SegmentLength, length, segmentCount * SegmentLength, category);
    }

    private PdfMemoryBlock CreateBlock(PdfMemoryArray array, int offset, int length, int size, int category)
    {
        _categorySizes[category] += size;

        return new PdfMemoryBlock(array, offset, length, size, category, array.GetGeneration(offset));
    }

    private PdfMemoryArray AddArray(int segmentCount)
    {
        PdfMemoryArray array = new(this, segmentCount);
        _arrays.Add(array);

        return array;
    }

    /// <summary>
    /// Returns the order of the smallest piece holding <paramref name="length"/> bytes.
    /// </summary>
    private int GetPieceOrder(int length)
    {
        int order = SmallestOrder;

        while ((1 << order) < length)
        {
            order++;
        }

        return order;
    }

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

    private static int GetPowerOfTwoOrder(int powerOfTwo)
    {
        int order = 0;

        while ((1 << order) < powerOfTwo)
        {
            order++;
        }

        return order;
    }
}
