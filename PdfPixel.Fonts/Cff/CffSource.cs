using System;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// The source a CFF font program's bytes are read from: the font's stream, together with the program's byte
/// range within it. Positions are relative to the start of the program.
/// </summary>
internal readonly struct CffSource
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CffSource"/> struct.
    /// </summary>
    /// <param name="stream">The font's source stream.</param>
    /// <param name="offset">Where the CFF program starts within <paramref name="stream"/>.</param>
    /// <param name="length">The length of the CFF program.</param>
    public CffSource(ReadOnlyFontStream stream, int offset, int length)
    {
        Stream = stream;
        Offset = offset;
        Length = length;
    }

    /// <summary>
    /// Gets the font's source stream.
    /// </summary>
    public ReadOnlyFontStream Stream { get; }

    /// <summary>
    /// Gets where the CFF program starts within <see cref="Stream"/>.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    /// Gets the length of the CFF program.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Reads up to <paramref name="length"/> bytes from <paramref name="position"/>, fewer where the program ends
    /// first, none where <paramref name="position"/> lies outside it.
    /// </summary>
    public byte[] Read(int position, int length)
    {
        if (position < 0 || position >= Length || length <= 0)
        {
            return Array.Empty<byte>();
        }

        return Stream.GetBytes(Offset + position, Math.Min(length, Length - position));
    }

    /// <summary>
    /// Reads the header and offsets of the INDEX at <paramref name="position"/>, or null when they are malformed or
    /// an entry lies outside the program. The returned positions are relative to the start of the program.
    /// </summary>
    public CffIndex? ReadIndex(int position)
    {
        byte[] header = Read(position, 3);

        if (header.Length < 2)
        {
            return null;
        }

        int count = (header[0] << 8) | header[1];

        if (count == 0)
        {
            return new CffIndex(0, position + 2, Array.Empty<int>(), position + 2);
        }

        if (header.Length < 3)
        {
            return null;
        }

        int offsetsLength = (count + 1) * header[2];
        byte[] indexHeader = Read(position, 3 + offsetsLength);
        CffBinaryReader reader = new(indexHeader);
        CffIndex? index = reader.ReadIndex();

        if (index == null)
        {
            return null;
        }

        CffIndex indexValue = index.Value;
        int dataStart = position + indexValue.DataStart;
        int[] offsets = indexValue.Offsets;

        for (int entryIndex = 0; entryIndex < indexValue.Count; entryIndex++)
        {
            int start = offsets[entryIndex] - 1;
            int end = offsets[entryIndex + 1] - 1;

            if (start < 0 || end < start || dataStart + end > Length)
            {
                return null;
            }
        }

        return new CffIndex(indexValue.Count, dataStart, offsets, position + indexValue.EndPosition);
    }

    /// <summary>
    /// Reads every entry of <paramref name="index"/>.
    /// </summary>
    public ReadOnlyMemory<byte>[] ReadEntries(in CffIndex index)
    {
        if (index.Count == 0)
        {
            return Array.Empty<ReadOnlyMemory<byte>>();
        }

        ReadOnlyMemory<byte> data = Read(index.DataStart, index.Offsets[index.Count] - 1);
        var entries = new ReadOnlyMemory<byte>[index.Count];

        for (int entryIndex = 0; entryIndex < entries.Length; entryIndex++)
        {
            int start = index.Offsets[entryIndex] - 1;
            int end = index.Offsets[entryIndex + 1] - 1;
            entries[entryIndex] = data.Slice(start, end - start);
        }

        return entries;
    }
}
