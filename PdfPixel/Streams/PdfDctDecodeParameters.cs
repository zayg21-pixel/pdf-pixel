namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a DCTDecode filter.
/// </summary>
public sealed class PdfDctDecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters.
    /// </summary>
    /// <param name="colorTransform">The color transformation of the samples, or <see langword="null"/> when absent.</param>
    public PdfDctDecodeParameters(PdfDctColorTransform? colorTransform) => ColorTransform = colorTransform;

    /// <summary>
    /// Color transformation of the samples (/ColorTransform), or null when absent.
    /// </summary>
    public PdfDctColorTransform? ColorTransform { get; }
}
