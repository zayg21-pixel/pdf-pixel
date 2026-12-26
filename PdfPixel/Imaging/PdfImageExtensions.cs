using PdfPixel.Imaging.Encoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging;

/// <summary>
/// Decoding of whole images into pixels.
/// </summary>
public static class PdfImageExtensions
{
    /// <summary>
    /// Decodes the whole image to unpremultiplied 8-bit RGBA pixels at its stored size, the larger of its own and its
    /// mask's when the mask is applied, or reduced to fit within <see cref="PdfImageDecodingParameters.MaximumSize"/>.
    /// A stencil mask image is black, its stencil as alpha.
    /// </summary>
    /// <param name="image">The image to decode.</param>
    /// <param name="parameters">Masks to apply, color conversion options and the size to fit within.</param>
    /// <param name="memoryPool">The pool working memory is rented from until the method returns.</param>
    /// <param name="observer">Observer notified as decoding progresses, which can cancel it.</param>
    /// <returns>The decoded pixels, laid out as <see cref="PdfImageSamples.Channels"/> describes.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static PdfImageSamples DecodePixels(
        this IPdfImage image,
        PdfImageDecodingParameters parameters,
        PdfMemoryPool memoryPool,
        IPdfExecutionObserver observer)
    {
        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }

        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        return PdfImagePixelDecoder.Decode(image, parameters, memoryPool, observer);
    }

    /// <summary>
    /// Decodes the whole image as <see cref="DecodePixels"/> does and encodes the pixels as an 8-bit PNG file
    /// with unpremultiplied alpha.
    /// </summary>
    /// <param name="image">The image to decode.</param>
    /// <param name="parameters">Masks to apply, color conversion options and the size to fit within.</param>
    /// <param name="memoryPool">The pool working memory is rented from until the method returns.</param>
    /// <param name="observer">Observer notified as decoding progresses, which can cancel it.</param>
    /// <returns>The complete PNG file.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static byte[] DecodePng(
        this IPdfImage image,
        PdfImageDecodingParameters parameters,
        PdfMemoryPool memoryPool,
        IPdfExecutionObserver observer)
    {
        return PdfImageSamplesPngEncoder.Encode(image.DecodePixels(parameters, memoryPool, observer));
    }
}
