using System.IO.Compression;

namespace PdfPixel.Png;

/// <summary>
/// Parameters controlling how a <see cref="PngRowWriter"/> writes an image.
/// </summary>
public sealed class PngWritingParameters
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PngWritingParameters Default => new();

    /// <summary>
    /// Deflate compression level of the image data and the ICC profile. Defaults to Optimal.
    /// </summary>
    public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;

    /// <summary>
    /// True to choose the filter type of each row by the minimum sum of absolute differences, with filter type None on
    /// indexed-color images and bit depths below 8; false for filter type None on every row. Defaults to true.
    /// </summary>
    public bool UseAdaptiveFiltering { get; set; } = true;

    /// <summary>
    /// Allocator of the memory the rows of an interlaced image are kept in. Defaults to <see cref="PngArrayAllocator"/>.
    /// </summary>
    public IPngMemoryAllocator Allocator { get; set; } = PngArrayAllocator.Instance;
}
