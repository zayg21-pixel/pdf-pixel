using System.Collections.Generic;

namespace PdfPixel.Memory;

/// <summary>
/// One segment of a <see cref="PdfMemoryArray"/>, split into power-of-two pieces that merge with their buddy when
/// freed.
/// </summary>
internal sealed class PdfMemorySegment
{
    private readonly int _start;
    private readonly int _segmentOrder;
    private readonly int _smallestOrder;

    // Offsets in the array of the free pieces, indexed by order minus the smallest order.
    private readonly HashSet<int>[] _freeOffsets;

    public PdfMemorySegment(PdfMemoryPool pool, int start)
    {
        _start = start;
        _segmentOrder = pool.SegmentOrder;
        _smallestOrder = pool.SmallestOrder;
        _freeOffsets = new HashSet<int>[_segmentOrder - _smallestOrder + 1];

        for (int index = 0; index < _freeOffsets.Length; index++)
        {
            _freeOffsets[index] = new HashSet<int>();
        }

        GetFreeOffsets(_segmentOrder).Add(start);
    }

    /// <summary>
    /// Gets the bytes of the segment held by pieces or by a block of whole segments.
    /// </summary>
    public int UsedBytes { get; private set; }

    /// <summary>
    /// Returns the smallest order of at least <paramref name="order"/> with a free piece, or <see langword="null"/>.
    /// </summary>
    public int? FindFreeOrder(int order)
    {
        for (int freeOrder = order; freeOrder <= _segmentOrder; freeOrder++)
        {
            if (GetFreeOffsets(freeOrder).Count > 0)
            {
                return freeOrder;
            }
        }

        return null;
    }

    /// <summary>
    /// Takes a piece of 2^<paramref name="order"/> bytes, splitting a larger free piece; the segment has a free piece of
    /// at least that order.
    /// </summary>
    public int Allocate(int order)
    {
        int freeOrder = order;

        while (GetFreeOffsets(freeOrder).Count == 0)
        {
            freeOrder++;
        }

        HashSet<int> freeOffsets = GetFreeOffsets(freeOrder);
        HashSet<int>.Enumerator enumerator = freeOffsets.GetEnumerator();
        enumerator.MoveNext();
        int offset = enumerator.Current;
        freeOffsets.Remove(offset);

        while (freeOrder > order)
        {
            freeOrder--;
            GetFreeOffsets(freeOrder).Add(offset + (1 << freeOrder));
        }

        UsedBytes += 1 << order;

        return offset;
    }

    /// <summary>
    /// Frees the piece of 2^<paramref name="order"/> bytes at <paramref name="offset"/>, merging it with its free
    /// buddies.
    /// </summary>
    public void Free(int offset, int order)
    {
        UsedBytes -= 1 << order;

        while (order < _segmentOrder)
        {
            int buddy = _start + ((offset - _start) ^ (1 << order));

            if (!GetFreeOffsets(order).Remove(buddy))
            {
                break;
            }

            if (buddy < offset)
            {
                offset = buddy;
            }

            order++;
        }

        GetFreeOffsets(order).Add(offset);
    }

    /// <summary>
    /// Takes the whole segment, which is free, for a block of whole segments.
    /// </summary>
    public void TakeWhole()
    {
        GetFreeOffsets(_segmentOrder).Remove(_start);
        UsedBytes = 1 << _segmentOrder;
    }

    /// <summary>
    /// Frees the whole segment taken by <see cref="TakeWhole"/>.
    /// </summary>
    public void ReleaseWhole()
    {
        GetFreeOffsets(_segmentOrder).Add(_start);
        UsedBytes = 0;
    }

    private HashSet<int> GetFreeOffsets(int order) => _freeOffsets[order - _smallestOrder];
}
