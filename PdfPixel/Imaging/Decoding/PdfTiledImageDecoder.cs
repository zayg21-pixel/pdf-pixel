using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// A decoder producing its samples in tiles, decoded into the image cache within the selected region and read through a
/// <see cref="PdfImageTileRowReader"/>.
/// </summary>
internal abstract class PdfTiledImageDecoder : PdfImageDecoder
{
    protected PdfTiledImageDecoder(PdfImage image)
        : base(image)
    {
    }

    /// <inheritdoc />
    protected sealed override PdfDecodedImageCache DecodedCache => Image.Document.ImageCache.Tiles;

    /// <summary>
    /// Returns the selected tile at <paramref name="tileIndex"/>, of the alpha when <paramref name="readsAlpha"/> is set,
    /// decoding it first when needed, or <see langword="null"/> when it cannot be produced.
    /// </summary>
    public abstract PdfImageTile? GetTile(int tileIndex, bool readsAlpha, IPdfExecutionObserver? observer);

    /// <inheritdoc />
    protected override IPdfImageRowReader CreateRowReaderCore(
        PdfImageSampleInfo samples,
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        return new PdfImageTileRowReader(this, readsAlpha, invertsSamples, samples, GetTileGrid(readsAlpha), window, observer, memoryPool, memoryCategory);
    }

    /// <inheritdoc />
    protected override long GetCacheCapacity(PdfImageCacheParameters cacheParameters) => cacheParameters.TileCacheCapacity;

    /// <summary>
    /// Returns the tile grid over the selected samples, of the alpha when <paramref name="readsAlpha"/> is set.
    /// </summary>
    protected abstract PdfTileInfo GetTileGrid(bool readsAlpha);
}
