namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// How an image source is resampled to its destination: the first three choose the interpolation where it is
/// enlarged, the samples averaged where it shrinks, unless the image asks for <see cref="PdfImageInterpolation.Nearest"/>
/// or <see cref="PdfImageInterpolation.Linear"/>; the last two resample it one way along every axis, whatever the image
/// asks.
/// </summary>
public enum PdfImageSourceInterpolation
{
    /// <summary>
    /// Linearly when the image asks for <see cref="PdfImageInterpolation.Smooth"/>, otherwise not at all.
    /// </summary>
    AsRequested,

    /// <summary>
    /// By area.
    /// </summary>
    ByArea,

    /// <summary>
    /// Never.
    /// </summary>
    Never,

    /// <summary>
    /// By the area of each destination sample's cell its source samples cover, enlarged or shrunk.
    /// </summary>
    ByCoveredArea,

    /// <summary>
    /// By the source sample under each destination sample's center, enlarged or shrunk.
    /// </summary>
    ByPoint
}
