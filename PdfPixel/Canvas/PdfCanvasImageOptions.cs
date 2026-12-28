using PdfPixel.Imaging;

namespace PdfPixel.Canvas;

/// <summary>
/// How a <see cref="PdfCanvasImage"/> is drawn, whatever it is made from.
/// </summary>
public sealed class PdfCanvasImageOptions
{
    /// <summary>
    /// How the image is resampled where it is enlarged or shrunk. Defaults to <see cref="PdfImageInterpolation.Default"/>.
    /// </summary>
    public PdfImageInterpolation Interpolation { get; set; } = PdfImageInterpolation.Default;

    /// <summary>
    /// Whether the colors are those of the ICC profile in the file, when it has one, instead of device colors. Defaults
    /// to true.
    /// </summary>
    public bool UseEmbeddedProfile { get; set; } = true;
}
