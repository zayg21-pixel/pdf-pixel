namespace PdfPixel.Memory;

/// <summary>
/// One segment of a <see cref="PdfMemoryArray"/>, split into power-of-two pieces that merge with their buddy when
/// freed; the pool's <see cref="PdfMemoryFreeLists"/> holds its free pieces.
/// </summary>
internal sealed class PdfMemorySegment
{
    private readonly int _smallestOrder;

    // The free list entry of the free piece starting at each smallest piece position, if one starts there.
    private readonly int[] _freeEntries;

    public PdfMemorySegment(PdfMemoryArray array, int start)
    {
        Array = array;
        Start = start;
        _smallestOrder = array.Pool.SmallestOrder;
        _freeEntries = new int[1 << (array.Pool.SegmentOrder - array.Pool.SmallestOrder)];
    }

    /// <summary>
    /// Gets the array the segment is part of.
    /// </summary>
    public PdfMemoryArray Array { get; }

    /// <summary>
    /// Gets the offset of the segment in its array.
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// Gets or sets the bytes of the segment held by pieces or by a block of whole segments.
    /// </summary>
    public int UsedBytes { get; set; }

    /// <summary>
    /// Returns the free list entry last recorded for a free piece starting at <paramref name="offset"/>, which is that
    /// piece's only while the entry still names it.
    /// </summary>
    public int GetFreeEntry(int offset) => _freeEntries[(offset - Start) >> _smallestOrder];

    public void SetFreeEntry(int offset, int entry) => _freeEntries[(offset - Start) >> _smallestOrder] = entry;
}
