using PdfPixel.Color;
using PdfPixel.Imaging.Decoding;

namespace PdfPixel.Imaging;

/// <summary>
/// An image: the decoder of its samples, how they are drawn and what masks them.
/// </summary>
public interface IPdfImage
{
    /// <summary>
    /// Gets the decoder of the samples, which holds their size and color space.
    /// </summary>
    PdfImageDecoder Decoder { get; }

    /// <summary>
    /// Gets how the image is resampled where it is enlarged or shrunk.
    /// </summary>
    PdfImageInterpolation Interpolation { get; }

    /// <summary>
    /// Gets the rendering intent, or <see langword="null"/> when not specified.
    /// </summary>
    PdfRenderingIntent? RenderingIntent { get; }

    /// <summary>
    /// Gets whether the image is a stencil mask itself, or what masks it.
    /// </summary>
    PdfImageMaskKind MaskKind { get; }

    /// <summary>
    /// Gets the image that masks this one when <see cref="MaskKind"/> is <see cref="PdfImageMaskKind.SoftMask"/> or
    /// <see cref="PdfImageMaskKind.Mask"/>, otherwise <see langword="null"/>.
    /// </summary>
    IPdfImage? MaskImage { get; }

    /// <summary>
    /// Gets the minimum and maximum code of each component masked out, before <see cref="PdfImageDecoder.Decode"/>, or
    /// <see langword="null"/> when none is.
    /// </summary>
    int[]? ColorKeyMask { get; }

    /// <summary>
    /// Gets, for a soft-mask image, the color the colors of the image it masks are premultiplied with, or
    /// <see langword="null"/> when they are not.
    /// </summary>
    PdfColor? Matte { get; }
}
