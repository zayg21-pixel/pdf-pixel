namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// How an image source is interpolated where it is enlarged.
/// </summary>
public enum PdfImageSourceInterpolation
{
    /// <summary>
    /// Linearly when the image asks for interpolation, otherwise not at all.
    /// </summary>
    AsRequested,

    /// <summary>
    /// By area, whatever the image asks.
    /// </summary>
    ByArea,

    /// <summary>
    /// Never, whatever the image asks.
    /// </summary>
    Never
}
