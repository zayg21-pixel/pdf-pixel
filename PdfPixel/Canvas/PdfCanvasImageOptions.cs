namespace PdfPixel.Canvas;

/// <summary>
/// How a <see cref="PdfCanvasImage"/> is drawn, whatever the format of its file.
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

    /// <summary>
    /// Whether the transparency in the file is applied, when it has any. Defaults to true.
    /// </summary>
    public bool UseEmbeddedAlpha { get; set; } = true;
}
