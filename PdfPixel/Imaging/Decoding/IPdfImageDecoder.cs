using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// The samples of an image drawn by the image rule: its tiles and how they are drawn.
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
    float[]? Matte { get; }

    /// <summary>
    /// Selects the tiles <see cref="GetTile"/> returns until the next selection: the smallest resolution with at least
    /// <paramref name="targetSize"/> samples per axis, and the part of the image that will be read. Decodes no tile.
    /// </summary>
    /// <param name="targetSize">The fewest samples per axis the image is drawn with.</param>
    /// <param name="region">The part of the unit square the image occupies that will be read, first row at the top; <see langword="null"/> for all of it.</param>
    /// <param name="tileSize">The edge length, in samples, of the tiles the image is decoded into when its encoding has no tiles of its own.</param>
    /// <param name="observer">Observer notified on progress; may be null.</param>
    PdfImageDecodeInfo SelectTiles(in PdfIntegerSize targetSize, PdfRectangle? region, int tileSize, IPdfExecutionObserver? observer);

    /// <summary>
    /// Returns the selected tile at <paramref name="tileIndex"/>, decoding it first when needed, or
    /// <see langword="null"/> when it cannot be produced.
    /// </summary>
    PdfImageTile? GetTile(int tileIndex, IPdfExecutionObserver? observer);

    /// <summary>
    /// Returns the selected alpha tile at <paramref name="tileIndex"/>, or <see langword="null"/> when the samples carry
    /// no alpha.
    /// </summary>
    PdfImageTile? GetAlphaTile(int tileIndex, IPdfExecutionObserver? observer);

    /// <summary>
    /// Returns the reader of <paramref name="window"/> of the selected samples: from the tiles, or, for an image
    /// decoded row by row whose decoded samples exceed <see cref="PdfImageCacheParameters.RowStreamingThreshold"/>,
    /// straight from its rows without caching them. Its row is rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until it is disposed.
    /// </summary>
    /// <param name="readsAlpha">Whether the alpha tiles are read instead of the color tiles.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="samples">The samples <see cref="SelectTiles"/> selected.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="cacheParameters">When the decoded data of the image is cached.</param>
    /// <param name="observer">Observer notified as samples are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the row is rented from.</param>
    /// <param name="memoryCategory">The category the row is rented in.</param>
    IPdfImageRowReader CreateRowReader(
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        in PdfIntegerRectangle window,
        PdfImageCacheParameters cacheParameters,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory);

    /// <summary>
    /// Releases the selected tiles; in <see cref="PdfImageCacheMode.Automatic"/> mode, then trims the cache the image's
    /// decoded data is kept in to its capacity.
    /// </summary>
    /// <param name="cacheParameters">When the decoded data of the image is dropped.</param>
    void ReleaseTiles(PdfImageCacheParameters cacheParameters);
}
