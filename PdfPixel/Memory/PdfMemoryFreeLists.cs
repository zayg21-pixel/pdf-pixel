using System;

namespace PdfPixel.Memory;

/// <summary>
/// The free pieces of every segment of a <see cref="PdfMemoryPool"/>, one doubly linked list per order, so that a piece
/// is found, taken and returned without searching the segments.
/// </summary>
internal sealed class PdfMemoryFreeLists
{
    private const int InitialCapacity = 64;

    private readonly int _smallestOrder;
    private readonly int?[] _heads;
    private Entry[] _entries = new Entry[InitialCapacity];
    private int _entryCount;
    private int? _recycled;

    public PdfMemoryFreeLists(int smallestOrder, int segmentOrder)
    {
        _smallestOrder = smallestOrder;
        _heads = new int?[segmentOrder - smallestOrder + 1];
    }

    /// <summary>
    /// Returns an entry of the smallest order of at least <paramref name="order"/> with a free piece, or
    /// <see langword="null"/>.
    /// </summary>
    public int? FindFirst(int order)
    {
        for (int orderIndex = order - _smallestOrder; orderIndex < _heads.Length; orderIndex++)
        {
            if (_heads[orderIndex] != null)
            {
                return _heads[orderIndex];
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the entry of the free piece of 2^<paramref name="order"/> bytes at <paramref name="offset"/> in
    /// <paramref name="segment"/>, or <see langword="null"/> when that piece is not free.
    /// </summary>
    public int? Find(PdfMemorySegment segment, int offset, int order)
    {
        int entry = segment.GetFreeEntry(offset);

        if (entry < _entryCount)
        {
            ref Entry item = ref _entries[entry];

            if (item.IsFree && item.Segment == segment && item.Offset == offset && item.Order == order)
            {
                return entry;
            }
        }

        return null;
    }

    public PdfMemorySegment GetSegment(int entry)
    {
        PdfMemorySegment? segment = _entries[entry].Segment;

        if (segment == null)
        {
            throw new InvalidOperationException("The entry holds no free piece.");
        }

        return segment;
    }

    public int GetOffset(int entry) => _entries[entry].Offset;

    public int GetOrder(int entry) => _entries[entry].Order;

    /// <summary>
    /// Records the free piece of 2^<paramref name="order"/> bytes at <paramref name="offset"/> in
    /// <paramref name="segment"/>.
    /// </summary>
    public void Add(PdfMemorySegment segment, int offset, int order)
    {
        int entry;

        if (_recycled != null)
        {
            entry = _recycled.Value;
            _recycled = _entries[entry].Next;
        }
        else
        {
            if (_entryCount == _entries.Length)
            {
                Array.Resize(ref _entries, _entries.Length * 2);
            }

            entry = _entryCount;
            _entryCount++;
        }

        int orderIndex = order - _smallestOrder;
        int? head = _heads[orderIndex];

        _entries[entry] = new Entry(segment, offset, order, isFree: true, next: head, previous: null);

        if (head != null)
        {
            _entries[head.Value].Previous = entry;
        }

        _heads[orderIndex] = entry;
        segment.SetFreeEntry(offset, entry);
    }

    /// <summary>
    /// Forgets the free piece of <paramref name="entry"/>, which is being taken or merged.
    /// </summary>
    public void Remove(int entry)
    {
        ref Entry item = ref _entries[entry];

        if (item.Previous != null)
        {
            _entries[item.Previous.Value].Next = item.Next;
        }
        else
        {
            _heads[item.Order - _smallestOrder] = item.Next;
        }

        if (item.Next != null)
        {
            _entries[item.Next.Value].Previous = item.Previous;
        }

        item = new Entry(segment: null, offset: 0, order: 0, isFree: false, next: _recycled, previous: null);
        _recycled = entry;
    }

    private struct Entry
    {
        public PdfMemorySegment? Segment;
        public int Offset;
        public int Order;
        public bool IsFree;
        public int? Next;
        public int? Previous;

        public Entry(PdfMemorySegment? segment, int offset, int order, bool isFree, int? next, int? previous)
        {
            Segment = segment;
            Offset = offset;
            Order = order;
            IsFree = isFree;
            Next = next;
            Previous = previous;
        }
    }
}
