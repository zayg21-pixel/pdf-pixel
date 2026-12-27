namespace PdfPixel.Canvas;

/// <summary>
/// The file format of a <see cref="PdfCanvasImage"/>.
/// </summary>
public enum PdfCanvasImageFormat
{
    /// <summary>
    /// JPEG.
    /// </summary>
    Jpeg,

    /// <summary>
    /// JPEG 2000, a JP2 file or a codestream alone.
    /// </summary>
    Jpeg2000,

    /// <summary>
    /// PNG.
    /// </summary>
    Png
}
