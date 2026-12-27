namespace PdfPixel.Canvas;

/// <summary>
/// How a <see cref="PdfCanvasImage"/> is drawn, whatever it is made from.
/// </summary>
public sealed class PdfCanvasImageOptions
{
    /// <summary>
    /// Whether the image is interpolated where it is enlarged. Defaults to false.
    /// </summary>
    public bool Interpolate { get; set; }

    /// <summary>
    /// Whether the colors are those of the ICC profile in the file, when it has one, instead of device colors. Defaults
    /// to true.
    /// </summary>
    public bool UseEmbeddedProfile { get; set; } = true;
}
