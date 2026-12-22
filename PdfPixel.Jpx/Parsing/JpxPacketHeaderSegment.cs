namespace PdfPixel.Jpx.Parsing;

/// <summary>
/// Position of the content of a PPM or PPT segment, or of a part of it, in the codestream.
/// </summary>
internal readonly struct JpxPacketHeaderSegment
{
    public JpxPacketHeaderSegment(byte index, int offset, int length)
    {
        Index = index;
        Offset = offset;
        Length = length;
    }

    /// <summary>
    /// Gets the index of the segment (Zppm or Zppt parameter).
    /// </summary>
    public byte Index { get; }

    /// <summary>
    /// Gets the offset of the content from the start of the codestream.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    /// Gets the length of the content in bytes.
    /// </summary>
    public int Length { get; }
}
