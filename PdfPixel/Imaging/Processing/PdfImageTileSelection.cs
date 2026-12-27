using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The tiles of one set of samples a decoder reads while an image is drawn, on a tile grid, within the region they are
/// decoded and cached in: found in or decoded into a <see cref="PdfDecodedImageCache"/>, each put into it once decoded.
/// </summary>
internal sealed class PdfImageTileSelection
{
    private readonly PdfImageDecoder _decoder;
    private readonly PdfDecodedImageCache _cache;
    private readonly PdfMemoryPool _memoryPool;
    private readonly int _plane;
    private readonly PdfMemoryBlock?[] _tiles;
    private readonly PdfMemoryBlock?[] _writtenTiles;
    private long _cacheCapacity;

    /// <summary>
    /// Initializes the selection of the tiles of <paramref name="samples"/> on <paramref name="grid"/>, of
    /// <paramref name="plane"/> of <paramref name="decoder"/>, found in and decoded into <paramref name="cache"/>, the
    /// whole grid selected.
    /// </summary>
    /// <param name="decoder">The decoder of the tiles, which identifies them in the cache.</param>
    /// <param name="cache">The cache the tiles are found in and put into.</param>
    /// <param name="memoryPool">The pool the tiles are rented from.</param>
    /// <param name="plane">The plane: 0 for the colors, 1 for an opacity channel decoded apart.</param>
    /// <param name="samples">The samples the tiles hold.</param>
    /// <param name="grid">The tile grid over the samples.</param>
    public PdfImageTileSelection(PdfImageDecoder decoder, PdfDecodedImageCache cache, PdfMemoryPool memoryPool, int plane, PdfImageSampleInfo samples, PdfTileInfo grid)
    {
        _decoder = decoder;
        _cache = cache;
        _memoryPool = memoryPool;
        _plane = plane;
        Samples = samples;
        Grid = grid;
        RegionTiles = GetRegionTileRange(grid, region: null);
        _tiles = new PdfMemoryBlock?[grid.TotalTiles];
        _writtenTiles = new PdfMemoryBlock?[grid.TotalTiles];
    }

    /// <summary>
    /// Gets the samples the tiles hold.
    /// </summary>
    public PdfImageSampleInfo Samples { get; }

    /// <summary>
    /// Gets the tile grid over the samples.
    /// </summary>
    public PdfTileInfo Grid { get; }

    /// <summary>
    /// Gets the tile columns and rows of the selected region.
    /// </summary>
    public PdfIntegerRectangle RegionTiles { get; private set; }

    /// <summary>
    /// Selects the tiles that <paramref name="region"/> of the unit square reaches, rounded outward, dropping every
    /// tile outside it; the tiles decoded from now on are put into the cache with <paramref name="cacheCapacity"/>.
    /// </summary>
    public void Select(PdfRectangle? region, long cacheCapacity)
    {
        _cacheCapacity = cacheCapacity;

        PdfIntegerRectangle regionTiles = GetRegionTileRange(Grid, region);

        if (RegionTiles != regionTiles)
        {
            EvictOutside(regionTiles);
            RegionTiles = regionTiles;
        }
    }

    /// <summary>
    /// Returns whether the tile at <paramref name="tileIndex"/> is decoded, looking for it in the cache.
    /// </summary>
    public bool Contains(int tileIndex)
    {
        if (_tiles[tileIndex] != null)
        {
            return true;
        }

        PdfMemoryBlock? cached = _cache.AcquireDecoded(_decoder, GetKey(tileIndex));

        if (cached == null)
        {
            return false;
        }

        _tiles[tileIndex] = cached;

        return true;
    }

    /// <summary>
    /// Returns the decoded tile at <paramref name="tileIndex"/>, or <see langword="null"/> when it is not decoded.
    /// </summary>
    public PdfImageTile? GetTile(int tileIndex)
    {
        PdfMemoryBlock? data = _tiles[tileIndex];

        if (data == null)
        {
            return null;
        }

        PdfIntegerRectangle bounds = Grid.GetTilePosition(tileIndex);

        return new PdfImageTile(data.Value, Samples.GetRowStride(bounds.Width), bounds, bounds.Left, Samples.BitsPerComponent, Samples.ComponentCount);
    }

    /// <summary>
    /// Returns the whole tile at <paramref name="tileIndex"/> to decode into, rented from the memory pool.
    /// </summary>
    public Span<byte> GetTileForWriting(int tileIndex) => RentTile(tileIndex).Span;

    /// <summary>
    /// Returns row <paramref name="row"/> of the tile at <paramref name="tileIndex"/> to decode into, rented from the
    /// memory pool.
    /// </summary>
    public Span<byte> GetRowForWriting(int tileIndex, int row)
    {
        PdfIntegerRectangle bounds = Grid.GetTilePosition(tileIndex);
        int rowStride = Samples.GetRowStride(bounds.Width);
        return RentTile(tileIndex).Segment.AsSpan((row - bounds.Top) * rowStride, rowStride);
    }

    /// <summary>
    /// Marks the tile at <paramref name="tileIndex"/>, written in full, as decoded and puts it into the cache.
    /// </summary>
    public void Complete(int tileIndex)
    {
        PdfMemoryBlock? block = _writtenTiles[tileIndex];

        if (block == null)
        {
            throw new InvalidOperationException("The tile was not written.");
        }

        _cache.PutDecoded(_decoder, GetKey(tileIndex), block.Value, _cacheCapacity);
        _tiles[tileIndex] = block.Value;
        _writtenTiles[tileIndex] = null;
    }

    /// <summary>
    /// Drops the tile at <paramref name="tileIndex"/>, decoded or not.
    /// </summary>
    public void Remove(int tileIndex)
    {
        if (_tiles[tileIndex] != null)
        {
            _cache.ReleaseDecoded(_decoder, GetKey(tileIndex));
            _tiles[tileIndex] = null;
        }

        _writtenTiles[tileIndex]?.Dispose();
        _writtenTiles[tileIndex] = null;
    }

    /// <summary>
    /// Drops every tile.
    /// </summary>
    public void Clear()
    {
        ReleaseTiles();
        DisposeWrittenTiles();
    }

    /// <summary>
    /// Drops the tiles outside <paramref name="tileRange"/>.
    /// </summary>
    private void EvictOutside(in PdfIntegerRectangle tileRange)
    {
        for (int tileIndex = 0; tileIndex < _tiles.Length; tileIndex++)
        {
            if (!Grid.IsTileInRange(tileIndex, tileRange))
            {
                Remove(tileIndex);
            }
        }
    }

    private PdfMemoryBlock RentTile(int tileIndex)
    {
        PdfMemoryBlock? block = _writtenTiles[tileIndex];

        if (block == null)
        {
            PdfIntegerRectangle bounds = Grid.GetTilePosition(tileIndex);
            int length = Samples.GetRowStride(bounds.Width) * bounds.Height;

            block = _memoryPool.Rent(length, (int)PdfMemoryCategory.ImageTiles);

            // Rows a truncated image never reaches stay zero.
            block.Value.Span.Clear();
            _writtenTiles[tileIndex] = block;
        }

        return block.Value;
    }

    /// <summary>
    /// Releases every decoded tile held in the cache.
    /// </summary>
    private void ReleaseTiles()
    {
        for (int tileIndex = 0; tileIndex < _tiles.Length; tileIndex++)
        {
            if (_tiles[tileIndex] != null)
            {
                _cache.ReleaseDecoded(_decoder, GetKey(tileIndex));
                _tiles[tileIndex] = null;
            }
        }
    }

    private void DisposeWrittenTiles()
    {
        for (int tileIndex = 0; tileIndex < _writtenTiles.Length; tileIndex++)
        {
            _writtenTiles[tileIndex]?.Dispose();
            _writtenTiles[tileIndex] = null;
        }
    }

    private PdfImageCacheKey GetKey(int tileIndex) => new(_plane, Samples.DescaleFactor, Grid.TileSize, tileIndex);

    /// <summary>
    /// Returns the tile columns and rows of <paramref name="grid"/> that <paramref name="region"/> of the unit square
    /// reaches, rounded outward.
    /// </summary>
    private static PdfIntegerRectangle GetRegionTileRange(PdfTileInfo grid, PdfRectangle? region)
    {
        PdfIntegerSize size = grid.ImageSize;
        PdfIntegerRectangle allSamples = new(0, 0, size.Width, size.Height);

        if (region == null)
        {
            return grid.GetTileRange(allSamples);
        }

        PdfRectangle unitRegion = region.Value;
        PdfIntegerRectangle sampleRegion = new(
            (int)Math.Floor(Math.Max(0, Math.Min(1, unitRegion.Left)) * size.Width),
            (int)Math.Floor(Math.Max(0, Math.Min(1, unitRegion.Top)) * size.Height),
            (int)Math.Ceiling(Math.Max(0, Math.Min(1, unitRegion.Right)) * size.Width),
            (int)Math.Ceiling(Math.Max(0, Math.Min(1, unitRegion.Bottom)) * size.Height));

        return grid.GetTileRange(PdfIntegerRectangle.Intersect(sampleRegion, allSamples));
    }
}
