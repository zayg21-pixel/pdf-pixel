using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Objects;
using PdfPixel.Streams;

namespace PdfPixel.Imaging;

/// <summary>
/// An image: its encoded samples, how they are drawn and what masks them.
/// </summary>
public interface IPdfImage
{
    /// <summary>
    /// Gets the encoded samples.
    /// </summary>
    PdfObjectStream Stream { get; }

    /// <summary>
    /// Gets the width in pixels.
    /// </summary>
    int Width { get; }

    /// <summary>
    /// Gets the height in pixels.
    /// </summary>
    int Height { get; }

    /// <summary>
    /// Gets the number of bits per color component.
    /// </summary>
    int BitsPerComponent { get; }

    /// <summary>
    /// Gets the color space of the samples, or <see langword="null"/> for a stencil mask and when the image declares
    /// none; the samples are then in the color space their data defines.
    /// </summary>
    PdfColorSpaceConverter? ColorSpace { get; }

    /// <summary>
    /// Gets the range each component is decoded to, or <see langword="null"/> for the defaults of the color space.
    /// </summary>
    PdfRange[]? Decode { get; }

    /// <summary>
    /// Gets whether the image asks to be interpolated where it is enlarged.
    /// </summary>
    bool Interpolate { get; }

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
    /// Gets the minimum and maximum code of each component masked out, before <see cref="Decode"/>, or
    /// <see langword="null"/> when none is.
    /// </summary>
    int[]? ColorKeyMask { get; }

    /// <summary>
    /// Gets, for a soft-mask image, the color the colors of the image it masks are premultiplied with, or
    /// <see langword="null"/> when they are not.
    /// </summary>
    PdfColor? Matte { get; }

    /// <summary>
    /// Gets the decoder of the samples.
    /// </summary>
    PdfImageDecoder Decoder { get; }
}
