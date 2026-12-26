namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a JBIG2Decode filter.
/// </summary>
public sealed class PdfJbig2DecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters.
    /// </summary>
    /// <param name="jbig2Globals">The JBIG2 globals, or <see langword="null"/> when there are none.</param>
    public PdfJbig2DecodeParameters(PdfJbig2Globals? jbig2Globals) => Jbig2Globals = jbig2Globals;

    /// <summary>
    /// JBIG2 globals (/JBIG2Globals), holding the shared symbol dictionaries defined outside the
    /// page stream. Null when no /JBIG2Globals is declared.
    /// </summary>
    public PdfJbig2Globals? Jbig2Globals { get; }
}
