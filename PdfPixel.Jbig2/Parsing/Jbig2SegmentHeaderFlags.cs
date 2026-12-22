namespace PdfPixel.Jbig2.Parsing;

/// <summary>
/// Parsed flags byte of a JBIG2 segment header (ITU-T T.88 Section 7.2.3).
/// </summary>
internal readonly struct Jbig2SegmentHeaderFlags
{
    /// <summary>
    /// Initializes the flags from the raw flags byte.
    /// </summary>
    /// <param name="flagsByte">Raw flags byte.</param>
    public Jbig2SegmentHeaderFlags(byte flagsByte)
    {
        Type = (Jbig2SegmentType)(flagsByte & 0x3F);
        PageAssociationSizeLong = (flagsByte & 0x40) != 0;
        RetainFlag = (flagsByte & 0x80) != 0;
    }

    /// <summary>
    /// Segment type code (bits 0–5).
    /// </summary>
    public Jbig2SegmentType Type { get; }

    /// <summary>
    /// Whether the page association size is long (4 bytes) or short (1 byte) (bit 6).
    /// </summary>
    public bool PageAssociationSizeLong { get; }

    /// <summary>
    /// Whether this segment's data should be retained after use (bit 7).
    /// </summary>
    public bool RetainFlag { get; }
}
