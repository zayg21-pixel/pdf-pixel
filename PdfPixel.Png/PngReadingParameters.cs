namespace PdfPixel.Png;

/// <summary>
/// Parameters controlling how a <see cref="PngRowReader"/> reads an image.
/// </summary>
public sealed class PngReadingParameters
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PngReadingParameters Default => new();

    /// <summary>
    /// Reduction of the produced size: 1, 2, 4 or 8. A reduced image holds every n-th pixel of every n-th row.
    /// Defaults to 1.
    /// </summary>
    public int DescaleFactor { get; set; } = 1;

    /// <summary>
    /// Allocator of the memory the rows of an interlaced image are kept in. Defaults to <see cref="PngArrayAllocator"/>.
    /// </summary>
    public IPngMemoryAllocator Allocator { get; set; } = PngArrayAllocator.Instance;
}
