using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The tiles of one set of samples a decoder reads while an image is drawn, found in or decoded into a
/// <see cref="PdfDecodedImageCache"/>, each put into it once decoded.
/// </summary>
internal sealed class PdfImageTileSelection
{
    private readonly PdfImage _image;
    private readonly PdfDecodedImageCache _cache;
    private readonly int _plane;
    private ReadOnlyMemory<byte>?[] _tiles = [];
    private PdfMemoryBlock?[] _writtenTiles = [];
    private PdfImageSampleInfo? _samples;

    /// <summary>
    /// Initializes the selection of the tiles of <paramref name="plane"/> of <paramref name="image"/>, found in and
    /// decoded into <paramref name="cache"/>.
    /// </summary>
    /// <param name="image">The image the tiles are decoded from.</param>
    /// <param name="cache">The cache the tiles are found in and put into.</param>
    /// <param name="plane">The plane: 0 for the colors, 1 for an opacity channel decoded apart.</param>
    public PdfImageTileSelection(PdfImage image, PdfDecodedImageCache cache, int plane)
    {
        _image = image;
        _cache = cache;
        _plane = plane;
    }

    /// <summary>
    /// Selects tiles of <paramref name="samples"/>, dropping every tile of other samples.
    /// </summary>
    public void SetSamples(PdfImageSampleInfo samples)
    {
        if (!ReferenceEquals(_samples, samples))
        {
            ReleaseTiles();
            DisposeWrittenTiles();
            _samples = samples;
            _tiles = new ReadOnlyMemory<byte>?[samples.Grid.TotalTiles];
            _writtenTiles = new PdfMemoryBlock?[samples.Grid.TotalTiles];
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

        ReadOnlyMemory<byte>? cached = _cache.AcquireDecoded(_image, GetKey(tileIndex));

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
        ReadOnlyMemory<byte>? data = _tiles[tileIndex];

        if (_samples == null || data == null)
        {
            return null;
        }

        PdfIntegerRectangle bounds = _samples.Grid.GetTilePosition(tileIndex);

        return new PdfImageTile(data.Value, GetRowStride(_samples, bounds.Width), bounds, bounds.Left, _samples.BitsPerComponent, _samples.ComponentCount);
    }

    /// <summary>
    /// Returns the whole tile at <paramref name="tileIndex"/> to decode into, rented from the memory pool.
    /// </summary>
    public Span<byte> GetTileForWriting(int tileIndex)
    {
        if (_samples == null)
        {
            throw new InvalidOperationException("No samples are set.");
        }

        return RentTile(tileIndex, _samples).Span;
    }

    /// <summary>
    /// Returns row <paramref name="row"/> of the tile at <paramref name="tileIndex"/> to decode into, rented from the
    /// memory pool.
    /// </summary>
    public Span<byte> GetRowForWriting(int tileIndex, int row)
    {
        if (_samples == null)
        {
            throw new InvalidOperationException("No samples are set.");
        }

        PdfIntegerRectangle bounds = _samples.Grid.GetTilePosition(tileIndex);
        int rowStride = GetRowStride(_samples, bounds.Width);
        Memory<byte> data = RentTile(tileIndex, _samples);

        return data.Span.Slice((row - bounds.Top) * rowStride, rowStride);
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

        _cache.PutDecoded(_image, GetKey(tileIndex), block.Value);
        _tiles[tileIndex] = block.Value.Memory;
        _writtenTiles[tileIndex] = null;
    }

    /// <summary>
    /// Drops the tiles outside <paramref name="tileRange"/>.
    /// </summary>
    public void EvictOutside(in PdfIntegerRectangle tileRange)
    {
        if (_samples == null)
        {
            return;
        }

        for (int tileIndex = 0; tileIndex < _tiles.Length; tileIndex++)
        {
            if (!_samples.Grid.IsTileInRange(tileIndex, tileRange))
            {
                Remove(tileIndex);
            }
        }
    }

    /// <summary>
    /// Drops the tile at <paramref name="tileIndex"/>, decoded or not.
    /// </summary>
    public void Remove(int tileIndex)
    {
        if (_tiles[tileIndex] != null)
        {
            _cache.ReleaseDecoded(_image, GetKey(tileIndex));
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
    /// Returns the number of bytes of a row of <paramref name="width"/> samples.
    /// </summary>
    public static int GetRowStride(PdfImageSampleInfo samples, int width) => ((width * samples.ComponentCount * samples.BitsPerComponent) + 7) / 8;

    private Memory<byte> RentTile(int tileIndex, PdfImageSampleInfo samples)
    {
        PdfMemoryBlock? block = _writtenTiles[tileIndex];

        if (block == null)
        {
            PdfIntegerRectangle bounds = samples.Grid.GetTilePosition(tileIndex);
            int length = GetRowStride(samples, bounds.Width) * bounds.Height;

            block = _image.Document.MemoryPool.Rent(length, (int)PdfMemoryCategory.ImageTiles);

            // Rows a truncated image never reaches stay zero.
            block.Value.Memory.Span.Clear();
            _writtenTiles[tileIndex] = block;
        }

        return block.Value.Memory;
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
                _cache.ReleaseDecoded(_image, GetKey(tileIndex));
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

    private PdfImageCacheKey GetKey(int tileIndex)
    {
        if (_samples == null)
        {
            throw new InvalidOperationException("No samples are set.");
        }

        PdfIntegerSize tileSize = new(_samples.Grid.TileWidth, _samples.Grid.TileHeight);

        return new PdfImageCacheKey(_plane, _samples.DescaleFactor, tileSize, tileIndex);
    }
}
