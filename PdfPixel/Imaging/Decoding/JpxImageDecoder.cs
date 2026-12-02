using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Jpx;
using PdfPixel.Memory;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Decodes JPEG 2000 images tile by tile, on the codestream's own tile grid: the color components through one tile
/// reader and, for /SMaskInData, the opacity component through another.
/// </summary>
internal class JpxImageDecoder : PdfImageDecoder
{
    private readonly JpxTileSource _colorTiles;
    private readonly JpxTileSource _alphaTiles;

    private JpxHeader? _header;
    private PdfColorSpaceConverter? _resolvedConverter;
    private int _descaleFactor;
    private bool _hasLayouts;

    public JpxImageDecoder(PdfImage image)
        : base(image)
    {
        _colorTiles = new JpxTileSource(plane: 0, image, DecodedCache);
        _alphaTiles = new JpxTileSource(plane: 1, image, DecodedCache);
    }

    protected sealed override PdfDecodedImageCache DecodedCache => Image.Document.ImageCache.Tiles;

    /// <inheritdoc />
    /// <remarks>
    /// The image is decoded on the codestream's own tiles, whatever <paramref name="tileSize"/> asks for.
    /// </remarks>
    public override PdfImageDecodeInfo SelectTiles(in PdfIntegerSize targetSize, PdfRectangle? region, int tileSize, IPdfExecutionObserver? observer)
    {
        EnsureLayouts(targetSize, observer);

        if (_colorTiles.SampleInfo == null)
        {
            throw new InvalidOperationException($"JPX image has no color components (Reference={Image.Reference}).");
        }

        _colorTiles.SelectRegion(region);
        _alphaTiles.SelectRegion(region);

        return new PdfImageDecodeInfo(_colorTiles.SampleInfo, _alphaTiles.SampleInfo);
    }

    public override PdfImageTile? GetTile(int tileIndex, IPdfExecutionObserver? observer) => GetSourceTile(_colorTiles, tileIndex, observer);

    public override PdfImageTile? GetAlphaTile(int tileIndex, IPdfExecutionObserver? observer) => GetSourceTile(_alphaTiles, tileIndex, observer);

    protected override void DropTiles()
    {
        _colorTiles.Clear();
        _alphaTiles.Clear();
    }

    protected override long GetCacheCapacity(PdfImageCacheParameters cacheParameters) => cacheParameters.TileCacheCapacity;

    /// <summary>
    /// Sets the tile layouts for the reduction carrying at least <paramref name="targetSize"/> samples, unless they
    /// are set for it.
    /// </summary>
    private void EnsureLayouts(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer)
    {
        JpxHeader header = EnsureHeader(observer);
        PdfColorSpaceConverter resolvedConverter = EnsureConverter(header);
        PdfIntegerSize sourceSize = new((int)header.Width, (int)header.Height);
        int descaleFactor = (header.CodingStyle != null)
            ? SelectDescaleFactor(sourceSize, targetSize, resolvedConverter, 1 << header.CodingStyle.DecompositionLevels)
            : 1;

        if (_hasLayouts && _descaleFactor == descaleFactor)
        {
            return;
        }

        _colorTiles.SetLayout(header, new JpxDecodingParameters(descaleFactor, GetColorComponents(header)), resolvedConverter);

        if (IncludesOpacityComponent() && header.OpacityComponentIndex >= 0)
        {
            // TODO: [MEDIUM] The second reader parses every tile's packet headers (tier 2) again and extracts the
            // tile parts of the whole codestream again; only tier 1 is split by component. One reader selecting the
            // color and opacity components, filling both caches on one decode of a tile, does both once.
            int[] opacityComponent = [header.OpacityComponentIndex];
            PdfColorSpaceConverter? grayColorSpace = PdfColorSpaceResolver.ResolveDeviceConverter(1);

            if (grayColorSpace == null)
            {
                throw new InvalidOperationException("No device color space has one component.");
            }

            _alphaTiles.SetLayout(header, new JpxDecodingParameters(descaleFactor, opacityComponent), grayColorSpace);
        }

        _descaleFactor = descaleFactor;
        _hasLayouts = true;
    }

    /// <summary>
    /// Returns the tile at <paramref name="tileIndex"/> of <paramref name="source"/>, decoding it from the codestream
    /// when the image cache does not hold it.
    /// </summary>
    private PdfImageTile? GetSourceTile(JpxTileSource source, int tileIndex, IPdfExecutionObserver? observer)
    {
        if (source.SampleInfo == null)
        {
            return null;
        }

        if (!source.Contains(tileIndex))
        {
            JpxHeader header = EnsureHeader(observer);

            source.DecodeTile(tileIndex, GetDecodedStream(observer).Slice(header.CodestreamOffset), observer);
        }

        return source.GetTile(tileIndex);
    }

    /// <summary>
    /// Whether the opacity channel of the codestream is the image's soft mask (ISO 32000-2 Table 87, SMaskInData).
    /// </summary>
    private bool IncludesOpacityComponent()
        => Image.MaskKind == PdfImageMaskKind.SoftMaskInData || Image.MaskKind == PdfImageMaskKind.PremultipliedSoftMaskInData;

    private JpxHeader EnsureHeader(IPdfExecutionObserver? observer)
    {
        if (_header != null)
        {
            return _header;
        }

        var header = JpxHeader.Parse(GetDecodedStream(observer).Span);

        _header = header;

        return header;
    }

    private PdfColorSpaceConverter EnsureConverter(JpxHeader header)
    {
        if (_resolvedConverter != null)
        {
            return _resolvedConverter;
        }

        PdfColorSpaceConverter? resolvedConverter = ResolveConverter(header);
        if (resolvedConverter == null)
        {
            throw new InvalidOperationException($"Cannot determine color space for JPX image with {header.ComponentCount} components (Reference={Image.Reference}).");
        }

        _resolvedConverter = resolvedConverter;

        return resolvedConverter;
    }

    /// <summary>
    /// Returns every component of the codestream but the cdef opacity component, in codestream order.
    /// </summary>
    private static int[] GetColorComponents(JpxHeader header)
    {
        var components = new int[GetColorComponentCount(header)];
        int index = 0;

        for (int component = 0; component < header.ComponentCount; component++)
        {
            if (component != header.OpacityComponentIndex)
            {
                components[index++] = component;
            }
        }

        return components;
    }

    private static int GetColorComponentCount(JpxHeader header)
    {
        if (header.OpacityComponentIndex >= 0)
        {
            return header.ComponentCount - 1;
        }

        return header.ComponentCount;
    }

    private PdfColorSpaceConverter? ResolveConverter(JpxHeader header)
    {
        int colorComponents = GetColorComponentCount(header);

        PdfColorSpaceConverter? converter = Image.ColorSpace;
        if (converter != null && (converter is PdfIndexedColorSpaceConverter || converter.Components == colorComponents))
        {
            return converter;
        }

        if (converter != null)
        {
            return converter;
        }

        return PdfColorSpaceResolver.ResolveDeviceConverter(colorComponents);
    }

    /// <summary>
    /// The tiles one tile reader decodes into the image cache, the selection dropping those outside the selected region;
    /// the reader is created on the first tile the cache does not hold and dropped with the selection, the working
    /// memory of each tile rented from the document's memory pool.
    /// </summary>
    private sealed class JpxTileSource
    {
        private readonly PdfImageTileSelection _tiles;
        private readonly JpxAllocator _allocator;
        private JpxHeader? _header;
        private JpxDecodingParameters _parameters;
        private JpxTileReader? _reader;
        private PdfIntegerRectangle? _regionTiles;

        public JpxTileSource(int plane, PdfImage image, PdfDecodedImageCache cache)
        {
            _tiles = new PdfImageTileSelection(image, cache, plane);
            _allocator = new JpxAllocator(image.Document.MemoryPool, (int)PdfMemoryCategory.ImageDecoding);
        }

        public PdfImageSampleInfo? SampleInfo { get; private set; }

        /// <summary>
        /// Reads tiles of the codestream of <paramref name="header"/> with <paramref name="parameters"/> from now on,
        /// dropping the tiles of the previous layout.
        /// </summary>
        public void SetLayout(JpxHeader header, in JpxDecodingParameters parameters, PdfColorSpaceConverter colorSpace)
        {
            JpxTileLayout layout = new(header, parameters);
            PdfTileInfo grid = new(new PdfIntegerSize(layout.Width, layout.Height), new PdfIntegerSize(layout.TileWidth, layout.TileHeight));

            _header = header;
            _parameters = parameters;
            _reader = null;
            SampleInfo = new PdfImageSampleInfo(grid, parameters.DescaleFactor, layout.BitsPerComponent, layout.ComponentCount, colorSpace);
            _regionTiles = null;
        }

        public void SelectRegion(PdfRectangle? region)
        {
            if (SampleInfo == null)
            {
                return;
            }

            PdfIntegerRectangle regionTiles = GetRegionTileRange(SampleInfo, region);

            _tiles.SetSamples(SampleInfo);

            if (_regionTiles != regionTiles)
            {
                _tiles.EvictOutside(regionTiles);
                _regionTiles = regionTiles;
            }
        }

        public bool Contains(int tileIndex) => _tiles.Contains(tileIndex);

        public PdfImageTile? GetTile(int tileIndex) => _tiles.GetTile(tileIndex);

        /// <summary>
        /// Decodes the tile at <paramref name="tileIndex"/> from <paramref name="codestream"/> into the image cache.
        /// </summary>
        public void DecodeTile(int tileIndex, in ReadOnlyMemory<byte> codestream, IPdfExecutionObserver? observer)
        {
            if (_header == null || SampleInfo == null)
            {
                throw new InvalidOperationException("No layout is set.");
            }

            if (_reader == null)
            {
                _reader = new JpxTileReader(_header, codestream, _allocator, _parameters);
            }

            PdfIntegerRectangle bounds = SampleInfo.Grid.GetTilePosition(tileIndex);
            Span<byte> tile = _tiles.GetTileForWriting(tileIndex);

            try
            {
                _reader.ReadTile(tileIndex, tile, PdfImageTileSelection.GetRowStride(SampleInfo, bounds.Width), 0, new JpxObserver(observer));
            }
            catch
            {
                _tiles.Remove(tileIndex);
                throw;
            }

            _tiles.Complete(tileIndex);
        }

        public void Clear()
        {
            _tiles.Clear();
            _reader = null;
            _regionTiles = null;
        }
    }

    private sealed class JpxObserver : IJpxExecutionObserver
    {
        private readonly IPdfExecutionObserver? _pdfObserver;

        public JpxObserver(IPdfExecutionObserver? pdfObserver) => _pdfObserver = pdfObserver;

        public void Notify() => _pdfObserver?.Notify();
    }

    private sealed class JpxAllocator : IJpxMemoryAllocator
    {
        private readonly PdfMemoryPool _pool;
        private readonly int _category;

        public JpxAllocator(PdfMemoryPool pool, int category)
        {
            _pool = pool;
            _category = category;
        }

        public IJpxMemory Rent(int length) => new JpxMemory(_pool.Rent(length, _category));
    }

    private sealed class JpxMemory : IJpxMemory
    {
        private readonly PdfMemoryBlock _block;

        public JpxMemory(in PdfMemoryBlock block) => _block = block;

        public Memory<byte> Memory => _block.Memory;

        public void Dispose() => _block.Dispose();
    }
}
