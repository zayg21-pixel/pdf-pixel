namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a DCTDecode filter.
/// </summary>
public sealed class PdfDctDecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters.
    /// </summary>
    /// <param name="colorTransform">
    /// The color transformation applied to the decoded samples: 0 = none, 1 = YUV to RGB (or YUVK to CMYK), or
    /// <see langword="null"/> when absent.
    /// </param>
    public PdfDctDecodeParameters(int? colorTransform) => ColorTransform = colorTransform;

    /// <summary>
    /// Color transformation applied to the decoded samples (/ColorTransform): 0 = none, 1 = YUV to RGB
    /// (or YUVK to CMYK). Null when absent.
    /// </summary>
    public int? ColorTransform { get; }
}
