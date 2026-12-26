using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The samples a decoder produces at one resolution: their size, reduction, depth, components, color space and ranges.
/// </summary>
public sealed class PdfImageSampleInfo
{
    /// <summary>
    /// Initializes the sample info.
    /// </summary>
    /// <param name="size">The number of decoded samples per axis.</param>
    /// <param name="descaleFactor">The power-of-two reduction the samples are decoded at; 1 for the stored size.</param>
    /// <param name="bitsPerComponent">The bit depth of a component.</param>
    /// <param name="componentCount">The number of color components of a sample.</param>
    /// <param name="colorSpace">The color space of the samples.</param>
    /// <param name="decode">The range each component is decoded to, or null for the defaults of the color space.</param>
    public PdfImageSampleInfo(
        in PdfIntegerSize size,
        int descaleFactor,
        int bitsPerComponent,
        int componentCount,
        PdfColorSpaceConverter colorSpace,
        PdfRange[]? decode)
    {
        Decode = decode;
        Size = size;
        DescaleFactor = descaleFactor;
        BitsPerComponent = bitsPerComponent;
        ComponentCount = componentCount;
        ColorSpace = colorSpace;
    }

    /// <summary>
    /// Gets the number of decoded samples per axis.
    /// </summary>
    public PdfIntegerSize Size { get; }

    /// <summary>
    /// Gets the power-of-two reduction the samples are decoded at; 1 for the stored size.
    /// </summary>
    public int DescaleFactor { get; }

    /// <summary>
    /// Gets the bit depth of a component.
    /// </summary>
    public int BitsPerComponent { get; }

    /// <summary>
    /// Gets the number of color components of a sample.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets the color space of the samples.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the range each component is decoded to, or <see langword="null"/> for the defaults of the color space.
    /// </summary>
    public PdfRange[]? Decode { get; }

    /// <summary>
    /// Returns the number of bytes of a row of <paramref name="width"/> samples, packed from bit 0.
    /// </summary>
    public int GetRowStride(int width) => ((width * ComponentCount * BitsPerComponent) + 7) / 8;
}
