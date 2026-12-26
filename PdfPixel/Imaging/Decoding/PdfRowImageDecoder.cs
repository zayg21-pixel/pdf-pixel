using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// A decoder producing its samples row by row: decoded into square tiles in the image cache within the selected region,
/// or, when they exceed <see cref="PdfImageCacheParameters.RowStreamingThreshold"/>, read straight from their rows by
/// each reader through a <see cref="PdfImageStreamRowReader"/>.
/// </summary>
internal abstract class PdfRowImageDecoder : PdfTiledImageDecoder
{
    private PdfImageTileSelection? _tiles;

    protected PdfRowImageDecoder(IPdfImage image, ILoggerFactory loggerFactory, PdfMemoryPool memoryPool, PdfImageCache imageCache)
        : base(image, loggerFactory, memoryPool, imageCache)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// A tile not decoded yet is decoded in one pass with every other missing tile of the selected region.
    /// </remarks>
    public override PdfImageTile? GetTile(int tileIndex, bool readsAlpha, IPdfExecutionObserver? observer)
    {
        if (_tiles == null)
        {
            throw new InvalidOperationException("No tiles are selected.");
        }

        if (readsAlpha)
        {
            return null;
        }
        else
        {
            if (!_tiles.Contains(tileIndex))
            {
                DecodeTiles(_tiles, tileIndex, observer);
            }

            return _tiles.GetTile(tileIndex);
        }
    }

    /// <summary>
    /// Starts decoding the rows of <paramref name="samples"/>, reconstructing at least <paramref name="regions"/>, in
    /// decoded samples.
    /// </summary>
    public abstract void BeginRows(PdfImageSampleInfo samples, IReadOnlyList<PdfIntegerRectangle> regions, IPdfExecutionObserver? observer);

    /// <summary>
    /// Reads the next row of every selected sample into <paramref name="destination"/>, the components of a
    /// sample packed together. Returns false once no further row can be produced.
    /// </summary>
    public abstract bool TryReadRow(in Span<byte> destination, IPdfExecutionObserver? observer);

    /// <summary>
    /// Releases the state of the rows begun by <see cref="BeginRows"/>.
    /// </summary>
    public abstract void EndRows();

    /// <inheritdoc />
    protected sealed override PdfImageDecodeInfo SelectSamplesCore(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
    {
        PdfImageSampleInfo samples = SelectDecodedSamples(targetSize, observer);
        PdfIntegerSize size = samples.Size;
        bool streamsRows = (long)samples.GetRowStride(size.Width) * size.Height > cacheParameters.RowStreamingThreshold;

        if (streamsRows)
        {
            _tiles?.Clear();
            _tiles = null;
        }
        else
        {
            if (_tiles == null || !ReferenceEquals(_tiles.Samples, samples) || _tiles.Grid.TileSize.Width != cacheParameters.TileSize)
            {
                PdfIntegerSize tileSize = new(cacheParameters.TileSize, cacheParameters.TileSize);

                _tiles?.Clear();
                _tiles = new PdfImageTileSelection(Image, DecodedCache, MemoryPool, plane: 0, samples, new PdfTileInfo(size, tileSize));
            }

            _tiles.Select(region, cacheParameters.TileCacheCapacity);
        }

        return new PdfImageDecodeInfo(samples, null);
    }

    /// <inheritdoc />
    protected sealed override IPdfImageRowReader CreateRowReaderCore(
        PdfImageSampleInfo samples,
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (_tiles == null)
        {
            return new PdfImageStreamRowReader(this, samples, invertsSamples, window, LoggerFactory, observer, memoryPool, memoryCategory);
        }
        else
        {
            return base.CreateRowReaderCore(samples, readsAlpha, invertsSamples, window, observer, memoryPool, memoryCategory);
        }
    }

    /// <inheritdoc />
    protected sealed override PdfTileInfo GetTileGrid(bool readsAlpha)
    {
        if (_tiles == null)
        {
            throw new InvalidOperationException("No tiles are selected.");
        }

        return _tiles.Grid;
    }

    /// <inheritdoc />
    protected sealed override void DropSamples() => _tiles?.Clear();

    /// <summary>
    /// Returns the samples the image is decoded to with at least <paramref name="targetSize"/> samples per axis.
    /// </summary>
    protected abstract PdfImageSampleInfo SelectDecodedSamples(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer);

    private void DecodeTiles(PdfImageTileSelection tiles, int requestedTileIndex, IPdfExecutionObserver? observer)
    {
        PdfImageSampleInfo sampleInfo = tiles.Samples;
        PdfTileInfo grid = tiles.Grid;
        PdfIntegerRectangle regionTiles = tiles.RegionTiles;
        List<int> tileIndexes = [requestedTileIndex];

        for (int row = regionTiles.Top; row < regionTiles.Bottom; row++)
        {
            for (int column = regionTiles.Left; column < regionTiles.Right; column++)
            {
                int tileIndex = grid.GetTileIndex(column, row);

                if (tileIndex != requestedTileIndex && !tiles.Contains(tileIndex))
                {
                    tileIndexes.Add(tileIndex);
                }
            }
        }

        List<PdfIntegerRectangle> regions = new(tileIndexes.Count);
        int bottom = 0;

        foreach (int tileIndex in tileIndexes)
        {
            PdfIntegerRectangle bounds = grid.GetTilePosition(tileIndex);

            regions.Add(bounds);
            bottom = Math.Max(bottom, bounds.Bottom);
            tiles.GetRowForWriting(tileIndex, bounds.Top);
        }

        int pixelBits = sampleInfo.ComponentCount * sampleInfo.BitsPerComponent;
        var rowBuffer = new byte[sampleInfo.GetRowStride(grid.ImageSize.Width)];

        try
        {
            BeginRows(sampleInfo, regions, observer);

            try
            {
                for (int row = 0; row < bottom; row++)
                {
                    if (!TryReadRow(rowBuffer, observer))
                    {
                        Logger.LogWarning("Image rows ended at row {Row} of {Height} ({Image}).", row, grid.ImageSize.Height, Image);
                        break;
                    }

                    for (int regionIndex = 0; regionIndex < regions.Count; regionIndex++)
                    {
                        PdfIntegerRectangle bounds = regions[regionIndex];

                        if (row < bounds.Top || row >= bounds.Bottom)
                        {
                            continue;
                        }

                        Span<byte> tileRow = tiles.GetRowForWriting(tileIndexes[regionIndex], row);

                        rowBuffer.AsSpan((bounds.Left * pixelBits) >> 3, tileRow.Length).CopyTo(tileRow);
                    }

                    observer?.Notify();
                }
            }
            finally
            {
                EndRows();
            }
        }
        catch
        {
            foreach (int tileIndex in tileIndexes)
            {
                tiles.Remove(tileIndex);
            }

            throw;
        }

        foreach (int tileIndex in tileIndexes)
        {
            tiles.Complete(tileIndex);
        }
    }
}
