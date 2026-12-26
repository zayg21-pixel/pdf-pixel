using PdfPixel.Objects;

namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a JBIG2Decode filter.
/// </summary>
public sealed class PdfJbig2DecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters with a globals stream that belongs to no PDF object.
    /// </summary>
    /// <param name="jbig2Globals">The JBIG2 globals stream, or <see langword="null"/> when there is none.</param>
    public PdfJbig2DecodeParameters(PdfObjectStream? jbig2Globals)
        : this(jbig2Globals, jbig2GlobalsReference: null)
    {
    }

    internal PdfJbig2DecodeParameters(PdfObjectStream? jbig2Globals, PdfReference? jbig2GlobalsReference)
    {
        Jbig2Globals = jbig2Globals;
        Jbig2GlobalsReference = jbig2GlobalsReference;
    }

    /// <summary>
    /// JBIG2 globals stream (/JBIG2Globals), holding the shared symbol dictionaries defined outside the
    /// page stream. Null when no /JBIG2Globals is declared.
    /// </summary>
    public PdfObjectStream? Jbig2Globals { get; }

    /// <summary>
    /// Reference of the object the JBIG2 globals stream was read from, under which its decoded segments
    /// are cached for every image sharing it, or null when it was read from none.
    /// </summary>
    public PdfReference? Jbig2GlobalsReference { get; }
}
