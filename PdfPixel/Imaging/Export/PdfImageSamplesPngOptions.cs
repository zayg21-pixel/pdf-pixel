using System.IO.Compression;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// Options of a PNG file <see cref="PdfImageSamples"/> are written to.
/// </summary>
public sealed class PdfImageSamplesPngOptions
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PdfImageSamplesPngOptions Default => new();

    /// <summary>
    /// Deflate compression level of the file. Defaults to Optimal.
    /// </summary>
    public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;
}
