using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// The samples of an image drawn by the image rule: how they are drawn, the resolution they are read at and their
/// rows.
/// </summary>
public interface IPdfImageDecoder
{
    /// <summary>
    /// Gets what masks the image.
    /// </summary>
    PdfImageMaskKind MaskKind { get; }


    /// <summary>
    /// Gets whether the image is a stencil mask painted in the fill paint.
    /// </summary>
    bool HasImageMask { get; }

    /// <summary>
    /// Gets the ranges the sample codes are decoded to, or <see langword="null"/> for the defaults of the color space.
    /// </summary>
    PdfRange[]? Decode { get; }

    /// <summary>
    /// Gets whether the image asks to be interpolated where it is enlarged.
    /// </summary>
    bool Interpolate { get; }

    /// <summary>
    /// Gets the minimum and maximum code of each component masked out, or <see langword="null"/> when none is.
    /// </summary>
    int[]? ColorKeyMask { get; }

    /// <summary>
    /// Gets the color the image's colors are premultiplied with by its soft mask, or <see langword="null"/> when they
    /// are not.
    /// </summary>
    PdfColor? Matte { get; }

    /// <summary>
    /// Selects the samples <see cref="CreateRowReader"/> reads until the next selection: the smallest resolution with
    /// at least <paramref name="targetSize"/> samples per axis, and the region decoded and cached. An image decoded row
    /// by row whose decoded samples exceed <see cref="PdfImageCacheParameters.RowStreamingThreshold"/> caches nothing:
    /// each reader reads its rows straight from the encoded data.
    /// </summary>
    /// <param name="targetSize">The fewest samples per axis the image is drawn with.</param>
    /// <param name="region">The part of the unit square the image occupies that is decoded and cached, first row at the top; <see langword="null"/> for all of it.</param>
    /// <param name="cacheParameters">How the decoded data of the image is cached.</param>
    /// <param name="observer">Observer notified on progress; may be null.</param>
    PdfImageDecodeInfo SelectSamples(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer);

    /// <summary>
    /// Returns the reader of <paramref name="window"/> of the selected samples, its row rented from
    /// <paramref name="memoryPool"/> in <paramref name="memoryCategory"/> until it is disposed.
    /// </summary>
    /// <param name="readsAlpha">Whether the selected alpha is read instead of the selected colors.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="observer">Observer notified as samples are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the row is rented from.</param>
    /// <param name="memoryCategory">The category the row is rented in.</param>
    IPdfImageRowReader CreateRowReader(
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory);

    /// <summary>
    /// Releases the selected samples; in <see cref="PdfImageCacheMode.Automatic"/> mode, then trims the cache the
    /// image's decoded data is kept in to its capacity.
    /// </summary>
    /// <param name="cacheParameters">When the decoded data of the image is dropped.</param>
    void ReleaseSamples(PdfImageCacheParameters cacheParameters);
}
