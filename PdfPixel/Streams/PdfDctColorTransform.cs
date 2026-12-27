namespace PdfPixel.Streams;

/// <summary>
/// The color transformation of DCT-encoded samples (/ColorTransform).
/// </summary>
public enum PdfDctColorTransform
{
    /// <summary>
    /// The samples are not transformed.
    /// </summary>
    None = 0,

    /// <summary>
    /// Three components are transformed from YCbCr to RGB, four from YCCK to CMYK.
    /// </summary>
    Ycc = 1
}
