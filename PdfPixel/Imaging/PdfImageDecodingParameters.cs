using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;

namespace PdfPixel.Imaging;

/// <summary>
/// Parameters controlling how <see cref="PdfImage.DecodePixels"/> decodes an image.
/// </summary>
public sealed class PdfImageDecodingParameters
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PdfImageDecodingParameters Default => new();

    /// <summary>
    /// When true, the image's mask (/SMask, /SMaskInData or /Mask) is applied as alpha. Defaults to true.
    /// </summary>
    public bool ApplyMask { get; set; } = true;

    /// <summary>
    /// Rendering intent images without their own /Intent are converted with. Defaults to RelativeColorimetric.
    /// </summary>
    public PdfRenderingIntent RenderingIntent { get; set; } = PdfRenderingIntent.RelativeColorimetric;

    /// <summary>
    /// Whether black point compensation is applied in color conversions. Defaults to true.
    /// </summary>
    public bool UseBlackPointCompensation { get; set; } = true;

    /// <summary>
    /// The color spaces device colors are interpreted in. Defaults to none, which converts each device color space as
    /// is.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; set; } = PdfDeviceColorMapping.None;

    /// <summary>
    /// Size the decoded image is reduced to fit within, keeping its aspect ratio, or <see langword="null"/>
    /// to decode at full size.
    /// </summary>
    public PdfIntegerSize? MaximumSize { get; set; }

    /// <summary>
    /// The edge length, in samples, of the tiles the image is decoded into when its encoding has no tiles of its own.
    /// </summary>
    public int ImageTileSize { get; set; } = 1024;

    /// <summary>
    /// When the decoded data of the image is dropped from the document's image cache.
    /// </summary>
    public PdfImageCacheParameters ImageCacheParameters { get; set; } = new();
}
