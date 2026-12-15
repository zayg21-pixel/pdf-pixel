namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// How an image source is resampled to its destination: the first three choose the interpolation where it is
/// enlarged, the samples averaged where it shrinks; the last two resample it one way along every axis.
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
