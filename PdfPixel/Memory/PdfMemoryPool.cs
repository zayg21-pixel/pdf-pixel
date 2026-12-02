using System;
using System.Collections.Generic;

namespace PdfPixel.Memory;

/// <summary>
/// Memory kept for reuse across every category it is rented for, with the bytes each category holds counted. Safe to use
/// from several threads. The pool trims itself after pauses in its use.
/// </summary>
public sealed partial class PdfMemoryPool : IDisposable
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
    private readonly PdfMemoryFreeLists _freeLists;
    private long _heldBytes;
    private long _rentedBytes;
    private long _allocatedBytes;
    private bool _isDisposed;

    /// <summary>
    /// Initializes an empty pool with the default categories, segments and trimming.
    /// </summary>
    public PdfMemoryPool()
        : this(DefaultCategoryCount, DefaultSegmentLength, DefaultSmallestBlockLength, DefaultMinimumTrimCapacity, DefaultTrimStepRatio, in DefaultTrimDelay)
    {
    }

    /// <summary>
    /// Initializes an empty pool counting <paramref name="categoryCount"/> categories, numbered from 0.
    /// </summary>
    /// <param name="categoryCount">The number of categories.</param>
    /// <param name="segmentLength">
    /// The bytes of each segment the pool allocates, a power of two; a longer block takes whole consecutive segments.
    /// </param>
    /// <param name="smallestBlockLength">The fewest bytes a block holds, a power of two up to the segment length.</param>
    /// <param name="minimumTrimCapacity">The bytes a trim step keeps at least.</param>
    /// <param name="trimStepRatio">
    /// The share of the last trim step's capacity the next step keeps at least, greater than 0 and less than 1.
    /// </param>
    /// <param name="trimDelay">The time without a rent or return after which the pool takes a trim step.</param>
    public PdfMemoryPool(int categoryCount, int segmentLength, int smallestBlockLength, long minimumTrimCapacity, float trimStepRatio, ref readonly TimeSpan trimDelay)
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

        if (minimumTrimCapacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumTrimCapacity));
        }

        if (!(trimStepRatio > 0 && trimStepRatio < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(trimStepRatio));
        }

        if (trimDelay <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(trimDelay));
        }

        _categorySizes = new long[categoryCount];
        SegmentLength = segmentLength;
        SegmentOrder = GetPowerOfTwoOrder(segmentLength);
        SmallestOrder = GetPowerOfTwoOrder(smallestBlockLength);
        _freeLists = new PdfMemoryFreeLists(SmallestOrder, SegmentOrder);
        _emptyArray = new PdfMemoryArray(this, segmentCount: 0);
        _minimumTrimCapacity = minimumTrimCapacity;
        _trimStepRatio = trimStepRatio;
        _trimDelayMilliseconds = (int)Math.Min(Math.Ceiling(trimDelay.TotalMilliseconds), int.MaxValue);
        _lastUseTicks = Environment.TickCount;
        PdfMemoryPoolCollectionCallback.Register(this);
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
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(PdfMemoryPool));
            }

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
    /// Returns what the pool holds and has rented now, and what it allocated and trimmed since it was created.
    /// </summary>
    public PdfMemoryPoolStatistics GetStatistics()
    {
        lock (_locker)
        {
            return new PdfMemoryPoolStatistics(
                _heldBytes,
                _rentedBytes,
                _peakRentedBytes,
                _arrays.Count,
                _allocatedBytes,
                _droppedBytes,
                _trimSteps,
                (long[])_categorySizes.Clone());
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

            _categorySizes[category] -= size;
            _rentedBytes -= size;

            if (!_isDisposed)
            {
                if (size > SegmentLength)
                {
                    ReleaseSegments(array, offset / SegmentLength, size / SegmentLength);
                }
                else
                {
                    FreePiece(array.Segments[offset / SegmentLength], offset, GetPowerOfTwoOrder(size));
                }

                RecordReturn();
            }
        }
    }

    /// <summary>
    /// Takes a piece of 2^<paramref name="order"/> bytes: the smallest free piece large enough, which is in a partly used
    /// segment unless only whole free segments are left, else a new array of one segment; what is split off stays free.
    /// </summary>
    private PdfMemoryBlock RentPiece(int order, int length, int category)
    {
        int? found = _freeLists.FindFirst(order);
        PdfMemorySegment segment;
        int offset;
        int freeOrder;

        if (found != null)
        {
            segment = _freeLists.GetSegment(found.Value);
            offset = _freeLists.GetOffset(found.Value);
            freeOrder = _freeLists.GetOrder(found.Value);
            _freeLists.Remove(found.Value);
        }
        else
        {
            segment = AddArray(segmentCount: 1).Segments[0];
            offset = segment.Start;
            freeOrder = SegmentOrder;
        }

        while (freeOrder > order)
        {
            freeOrder--;
            _freeLists.Add(segment, offset + (1 << freeOrder), freeOrder);
        }

        segment.UsedBytes += 1 << order;

        return CreateBlock(segment.Array, offset, length, 1 << order, category);
    }

    /// <summary>
    /// Frees the piece of 2^<paramref name="order"/> bytes at <paramref name="offset"/> in <paramref name="segment"/>,
    /// merging it with its free buddies.
    /// </summary>
    private void FreePiece(PdfMemorySegment segment, int offset, int order)
    {
        segment.UsedBytes -= 1 << order;

        while (order < SegmentOrder)
        {
            int buddy = segment.Start + ((offset - segment.Start) ^ (1 << order));
            int? buddyEntry = _freeLists.Find(segment, buddy, order);

            if (buddyEntry == null)
            {
                break;
            }

            _freeLists.Remove(buddyEntry.Value);
            offset = Math.Min(offset, buddy);
            order++;
        }

        _freeLists.Add(segment, offset, order);
    }

    /// <summary>
    /// Takes the <paramref name="segmentCount"/> free segments from <paramref name="firstSegment"/> of
    /// <paramref name="array"/> for one block.
    /// </summary>
    private void TakeSegments(PdfMemoryArray array, int firstSegment, int segmentCount)
    {
        for (int index = firstSegment; index < firstSegment + segmentCount; index++)
        {
            PdfMemorySegment segment = array.Segments[index];
            int? entry = _freeLists.Find(segment, segment.Start, SegmentOrder);

            if (entry != null)
            {
                _freeLists.Remove(entry.Value);
            }

            segment.UsedBytes = SegmentLength;
        }
    }

    /// <summary>
    /// Removes the free whole segments of <paramref name="array"/>, which the pool is dropping, from the free lists.
    /// </summary>
    private void ForgetFreeSegments(PdfMemoryArray array)
    {
        foreach (PdfMemorySegment segment in array.Segments)
        {
            int? entry = _freeLists.Find(segment, segment.Start, SegmentOrder);

            if (entry != null)
            {
                _freeLists.Remove(entry.Value);
            }
        }
    }

    private void ReleaseSegments(PdfMemoryArray array, int firstSegment, int segmentCount)
    {
        for (int index = firstSegment; index < firstSegment + segmentCount; index++)
        {
            PdfMemorySegment segment = array.Segments[index];
            segment.UsedBytes = 0;
            _freeLists.Add(segment, segment.Start, SegmentOrder);
        }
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

        TakeSegments(foundArray, firstSegment, segmentCount);

        return CreateBlock(foundArray, firstSegment * SegmentLength, length, segmentCount * SegmentLength, category);
    }

    private PdfMemoryBlock CreateBlock(PdfMemoryArray array, int offset, int length, int size, int category)
    {
        _categorySizes[category] += size;
        _rentedBytes += size;
        _peakRentedBytes = Math.Max(_peakRentedBytes, _rentedBytes);
        _lastUseTicks = Environment.TickCount;

        return new PdfMemoryBlock(array, offset, length, size, category, array.GetGeneration(offset));
    }

    /// <summary>
    /// Adds an array of <paramref name="segmentCount"/> segments, all taken at once by the caller and so not free.
    /// </summary>
    private PdfMemoryArray AddArray(int segmentCount)
    {
        PdfMemoryArray array = new(this, segmentCount);
        _arrays.Add(array);
        _heldBytes += array.Bytes.Length;
        _allocatedBytes += array.Bytes.Length;
        _lastTrimCapacity = null;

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

    /// <summary>
    /// Stops trimming and lets go of every array; blocks still rented stay valid until they are returned, but no block
    /// can be rented anymore.
    /// </summary>
    public void Dispose()
    {
        lock (_locker)
        {
            _isDisposed = true;

            foreach (PdfMemoryArray array in _arrays)
            {
                ForgetFreeSegments(array);
            }

            _arrays.Clear();
            _heldBytes = 0;
        }
    }
}
