namespace PdfPixel.Memory;

/// <summary>
/// One array of a <see cref="PdfMemoryPool"/>, made of consecutive segments of the pool's segment length.
/// </summary>
internal sealed class PdfMemoryArray
{
    private readonly int _smallestOrder;

    // One generation per smallest piece, advanced when the block starting there is returned.
    private readonly int[] _generations;

    public PdfMemoryArray(PdfMemoryPool pool, int segmentCount)
    {
        Pool = pool;
        _smallestOrder = pool.SmallestOrder;
        Bytes = new byte[segmentCount * pool.SegmentLength];
        Segments = new PdfMemorySegment[segmentCount];
        _generations = new int[Bytes.Length >> _smallestOrder];

        for (int index = 0; index < segmentCount; index++)
        {
            Segments[index] = new PdfMemorySegment(pool, index * pool.SegmentLength);
        }
    }

    public PdfMemoryPool Pool { get; }

    public byte[] Bytes { get; }

    public PdfMemorySegment[] Segments { get; }

    public int GetGeneration(int offset) => _generations[offset >> _smallestOrder];

    /// <summary>
    /// Advances the generation at <paramref name="offset"/> when it is <paramref name="generation"/>; returns whether
    /// it was.
    /// </summary>
    public bool AdvanceGeneration(int offset, int generation)
    {
        int index = offset >> _smallestOrder;

        if (_generations[index] != generation)
        {
            return false;
        }

        _generations[index]++;

        return true;
    }

    /// <summary>
    /// Returns the first of <paramref name="segmentCount"/> free consecutive segments, or <see langword="null"/>.
    /// </summary>
    public int? FindFreeSegments(int segmentCount)
    {
        int runLength = 0;

        for (int index = 0; index < Segments.Length; index++)
        {
            if (Segments[index].UsedBytes == 0)
            {
                runLength++;

                if (runLength == segmentCount)
                {
                    return index - segmentCount + 1;
                }
            }
            else
            {
                runLength = 0;
            }
        }

        return null;
    }

    public void TakeSegments(int firstSegment, int segmentCount)
    {
        for (int index = firstSegment; index < firstSegment + segmentCount; index++)
        {
            Segments[index].TakeWhole();
        }
    }

    public void ReleaseSegments(int firstSegment, int segmentCount)
    {
        for (int index = firstSegment; index < firstSegment + segmentCount; index++)
        {
            Segments[index].ReleaseWhole();
        }
    }
}
