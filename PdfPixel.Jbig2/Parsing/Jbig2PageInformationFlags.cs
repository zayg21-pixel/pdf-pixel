using PdfPixel.Jbig2.Decoding;

namespace PdfPixel.Jbig2.Parsing;

/// <summary>
/// Parsed flags byte of a JBIG2 page information segment (ITU-T T.88 Section 7.4.8.5).
/// </summary>
internal readonly struct Jbig2PageInformationFlags
{
    /// <summary>
    /// Initializes the flags from the raw flags byte.
    /// </summary>
    /// <param name="flagsByte">Raw flags byte.</param>
    public Jbig2PageInformationFlags(byte flagsByte)
    {
        DefaultPixel = (byte)((flagsByte >> 2) & 1);
        CombinationOperator = (Jbig2CombinationOperator)((flagsByte >> 3) & 0x03);
        RequiresBuffer = (flagsByte & 0x20) == 0;
    }

    /// <summary>
    /// Default pixel value for the page buffer (bit 2).
    /// </summary>
    public byte DefaultPixel { get; }

    /// <summary>
    /// Combination operator used when compositing regions onto the page buffer (bits 3–4).
    /// </summary>
    public Jbig2CombinationOperator CombinationOperator { get; }

    /// <summary>
    /// Whether the page requires a page buffer (bit 5 clear).
    /// </summary>
    public bool RequiresBuffer { get; }
}
