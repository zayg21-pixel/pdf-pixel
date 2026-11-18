using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The tiles of one set of samples a decoder reads while an image is drawn, found in or decoded into its document's
/// <see cref="PdfImageCache"/>, each put into it once decoded.
/// </summary>
internal sealed class PdfImageTileSelection
{
    private ReadOnlyMemory<byte>?[] _tiles = [];
    private PdfMemoryBlock?[] _writtenTiles = [];
    private PdfImageSampleInfo? _samples;
    private int _plane;
    private PdfImage? _image;

    /// <summary>
    /// Selects tiles of <paramref name="samples"/> of <paramref name="plane"/>, dropping every tile of other samples.
    /// </summary>
    public void SetSamples(PdfImageSampleInfo samples, int plane)
    {
        if (!ReferenceEquals(_samples, samples))
        {
            DisposeWrittenTiles();
            _samples = samples;
            _plane = plane;
            _tiles = new ReadOnlyMemory<byte>?[samples.Grid.TotalTiles];
            _writtenTiles = new PdfMemoryBlock?[samples.Grid.TotalTiles];
        }
    }

    /// <summary>
    /// Finds and decodes the tiles of <paramref name="image"/> in its document's image cache from now on.
    /// </summary>
    public void SetImage(PdfImage image) => _image = image ?? throw new ArgumentNullException(nameof(image));

    /// <summary>
    /// Returns whether the tile at <paramref name="tileIndex"/> is decoded, looking for it in the cache.
    /// </summary>
    public bool Contains(int tileIndex)
    {
        if (_tiles[tileIndex] != null)
        {
            return true;
        }

        PdfImage image = GetImage();
        ReadOnlyMemory<byte>? cached = image.Document.ObjectCache.Images.FindDecoded(image, GetKey(tileIndex));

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

        PdfImage image = GetImage();

        image.Document.ObjectCache.Images.PutDecoded(image, GetKey(tileIndex), block.Value);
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
        _writtenTiles[tileIndex]?.Dispose();
        _tiles[tileIndex] = null;
        _writtenTiles[tileIndex] = null;
    }

    /// <summary>
    /// Drops every tile and the image.
    /// </summary>
    public void Clear()
    {
        DisposeWrittenTiles();
        Array.Clear(_tiles, 0, _tiles.Length);
        _image = null;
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

            block = GetImage().Document.MemoryPool.Rent(length, (int)PdfMemoryCategory.ImageData);

            // Rows a truncated image never reaches stay zero.
            block.Value.Memory.Span.Clear();
            _writtenTiles[tileIndex] = block;
        }

        return block.Value.Memory;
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

    private PdfImage GetImage()
    {
        if (_image == null)
        {
            throw new InvalidOperationException("No image is set.");
        }

        return _image;
    }
}
