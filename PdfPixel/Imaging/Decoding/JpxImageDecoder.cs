using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Jpx;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Decodes JPEG 2000 images tile by tile, on the codestream's own tile grid: the color channels through one tile
/// reader and, for /SMaskInData, the opacity channel through another. A palette of the data is applied, unless the
/// image's /ColorSpace is Indexed, which takes the palette indices themselves.
/// </summary>
internal sealed class JpxImageDecoder : PdfTiledImageDecoder
{
    private readonly PdfObjectStream _stream;
    private readonly bool _readsOpacityChannel;
    private readonly JpxTileSource _colorTiles;
    private readonly JpxTileSource _alphaTiles;

    private PdfMemoryBlock? _encodedData;
    private JpxHeader? _header;
    private PdfColorSpaceConverter? _resolvedConverter;
    private JpxYccMode _yccMode;
    private int _descaleFactor;
    private bool _hasLayouts;

    public JpxImageDecoder(
        PdfObjectStream stream,
        int width,
        int height,
        int bitsPerComponent,
        PdfColorSpaceConverter? colorSpace,
        PdfRange[]? decode,
        bool readsOpacityChannel,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache)
        : base(width, height, bitsPerComponent, colorSpace, decode, loggerFactory, memoryPool, imageCache)
    {
        _stream = stream;
        _readsOpacityChannel = readsOpacityChannel;
        _colorTiles = new JpxTileSource(plane: 0, this, DecodedCache, memoryPool);
        _alphaTiles = new JpxTileSource(plane: 1, this, DecodedCache, memoryPool);
    }

    /// <inheritdoc />
    public override PdfImageTile? GetTile(int tileIndex, bool readsAlpha, IPdfExecutionObserver? observer) => GetSourceTile(GetSource(readsAlpha), tileIndex, observer);

    /// <inheritdoc />
    /// <remarks>
    /// The image is decoded on the codestream's own tiles, whatever <see cref="PdfImageCacheParameters.TileSize"/> asks
    /// for.
    /// </remarks>
    protected override PdfImageDecodeInfo SelectSamplesCore(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
    {
        EnsureLayouts(targetSize, observer);

        PdfImageTileSelection? colorTiles = _colorTiles.Tiles;
        PdfImageTileSelection? alphaTiles = _alphaTiles.Tiles;

        if (colorTiles == null)
        {
            throw new InvalidOperationException("JPX image has no color components.");
        }

        colorTiles.Select(region, cacheParameters.TileCacheCapacity);
        alphaTiles?.Select(region, cacheParameters.TileCacheCapacity);

        return new PdfImageDecodeInfo(colorTiles.Samples, alphaTiles?.Samples);
    }

    /// <inheritdoc />
    protected override PdfTileInfo GetTileGrid(bool readsAlpha)
    {
        PdfImageTileSelection? tiles = GetSource(readsAlpha).Tiles;

        if (tiles == null)
        {
            throw new InvalidOperationException("No layout is set.");
        }

        return tiles.Grid;
    }

    /// <inheritdoc />
    protected override void DropSamples()
    {
        _colorTiles.Clear();
        _alphaTiles.Clear();
        _encodedData?.Dispose();
        _encodedData = null;
    }

    /// <summary>
    /// Returns the JPEG 2000 data, held until the samples are released.
    /// </summary>
    private ReadOnlyMemory<byte> GetEncodedData(IPdfExecutionObserver? observer)
    {
        if (_encodedData == null)
        {
            _encodedData = _stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        }

        return _encodedData.Value.Segment;
    }

    private JpxTileSource GetSource(bool readsAlpha)
    {
        if (readsAlpha)
        {
            return _alphaTiles;
        }
        else
        {
            return _colorTiles;
        }
    }

    /// <summary>
    /// Sets the tile layouts for the reduction carrying at least <paramref name="targetSize"/> samples, unless they
    /// are set for it.
    /// </summary>
    private void EnsureLayouts(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer)
    {
        JpxHeader header = EnsureHeader(observer);
        PdfColorSpaceConverter resolvedConverter = EnsureConverter(header);
        PdfIntegerSize sourceSize = new((int)header.Width, (int)header.Height);
        // Palette indices cannot be reconstructed at a reduced size, which averages them.
        int descaleFactor = (header.CodingStyle != null && !header.HasPalette)
            ? SelectDescaleFactor(sourceSize, targetSize, resolvedConverter, 1 << header.GetMinimumDecompositionLevels())
            : 1;

        if (_hasLayouts && _descaleFactor == descaleFactor)
        {
            return;
        }

        JpxDecodingParameters colorParameters = new(descaleFactor, GetColorChannels(header), _yccMode, AppliesPalette());

        _colorTiles.SetLayout(header, colorParameters, resolvedConverter, GetDecode());

        if (_readsOpacityChannel && header.OpacityChannelIndex >= 0)
        {
            int[] opacityChannel = [header.OpacityChannelIndex];
            PdfColorSpaceConverter? grayColorSpace = PdfColorSpaceResolver.ResolveDeviceConverter(1);

            if (grayColorSpace == null)
            {
                throw new InvalidOperationException("No device color space has one component.");
            }

            _alphaTiles.SetLayout(header, new JpxDecodingParameters(descaleFactor, opacityChannel), grayColorSpace, decode: null);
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
        PdfImageTileSelection? tiles = source.Tiles;

        if (tiles == null)
        {
            return null;
        }

        if (!tiles.Contains(tileIndex))
        {
            JpxHeader header = EnsureHeader(observer);

            source.DecodeTile(tiles, tileIndex, GetEncodedData(observer).Slice(header.CodestreamOffset), observer);
        }

        return tiles.GetTile(tileIndex);
    }

    /// <summary>
    /// Returns the image's /Decode, ignored when the image has no color space (ISO 32000-2 7.4.9).
    /// </summary>
    private PdfRange[]? GetDecode()
    {
        if (ColorSpace == null)
        {
            return null;
        }
        else
        {
            return Decode;
        }
    }

    /// <summary>
    /// Whether a palette of the data gives the color channels: not when the image's /ColorSpace is Indexed, which looks
    /// up the codestream's indices itself.
    /// </summary>
    private bool AppliesPalette() => ColorSpace is not PdfIndexedColorSpaceConverter;

    private JpxHeader EnsureHeader(IPdfExecutionObserver? observer)
    {
        if (_header != null)
        {
            return _header;
        }

        var header = JpxHeader.Parse(GetEncodedData(observer).Span);

        _header = header;

        return header;
    }

    /// <summary>
    /// Resolves the color space of the image, the data's own being that of the usable colr box specification of highest
    /// precedence and best approximation, the first in the file among equals, otherwise the device color space of the
    /// ordinary channel count; and how the codestream's sYCC is converted, which the selected specification decides.
    /// </summary>
    private PdfColorSpaceConverter EnsureConverter(JpxHeader header)
    {
        if (_resolvedConverter == null)
        {
            int channelCount = GetColorChannels(header).Length;
            JpxColorSpecification? selected = null;
            PdfColorSpaceConverter? dataColorSpace = null;

            foreach (JpxColorSpecification specification in header.ColorSpecifications)
            {
                if (selected == null || specification.Precedes(selected))
                {
                    PdfColorSpaceConverter? colorSpace = GetSpecifiedColorSpace(specification, channelCount);

                    if (colorSpace != null)
                    {
                        selected = specification;
                        dataColorSpace = colorSpace;
                    }
                }
            }

            if (dataColorSpace == null)
            {
                dataColorSpace = PdfColorSpaceResolver.ResolveDeviceConverter(channelCount);
            }

            _yccMode = GetYccMode(header, selected);
            _resolvedConverter = ResolveColorSpace(dataColorSpace);
        }

        return _resolvedConverter;
    }

    /// <summary>
    /// Returns every channel of the image but the cdef opacity channel, in order; when the palette is not applied,
    /// every component of the codestream but the one that is the opacity channel.
    /// </summary>
    private int[] GetColorChannels(JpxHeader header)
    {
        int channelCount = header.ChannelMappings.Count;
        int excludedChannel = header.OpacityChannelIndex;

        if (!AppliesPalette())
        {
            channelCount = header.ComponentCount;

            if (excludedChannel >= 0)
            {
                JpxChannelMapping opacityMapping = header.ChannelMappings[excludedChannel];

                excludedChannel = (opacityMapping.PaletteColumn == null) ? opacityMapping.ComponentIndex : -1;
            }
        }

        List<int> channels = [];

        for (int channel = 0; channel < channelCount; channel++)
        {
            if (channel != excludedChannel)
            {
                channels.Add(channel);
            }
        }

        return [.. channels];
    }

    /// <summary>
    /// Returns how the codestream's first three channels are converted from sYCC: always when
    /// <paramref name="selected"/> is enumerated sYCC, by the decoder's own rule when the codestream has no colr
    /// specification, and never otherwise.
    /// </summary>
    private static JpxYccMode GetYccMode(JpxHeader header, JpxColorSpecification? selected)
    {
        if (selected != null
            && selected.Method == JpxColorSpecificationMethod.Enumerated
            && selected.EnumeratedColorSpace == JpxEnumeratedColorSpace.StandardYcc)
        {
            return JpxYccMode.ForceYcc;
        }
        else if (header.ColorSpecifications.Count == 0)
        {
            return JpxYccMode.Default;
        }
        else
        {
            return JpxYccMode.NoYcc;
        }
    }

    /// <summary>
    /// Returns the color space <paramref name="specification"/> gives the <paramref name="channelCount"/> ordinary
    /// channels, or <see langword="null"/> when it is not supported or has another number of components.
    /// </summary>
    private static PdfColorSpaceConverter? GetSpecifiedColorSpace(JpxColorSpecification specification, int channelCount)
    {
        PdfColorSpaceConverter? colorSpace = null;

        switch (specification.Method)
        {
            case JpxColorSpecificationMethod.Enumerated:
            {
                colorSpace = GetEnumeratedColorSpace(specification.EnumeratedColorSpace);
                break;
            }
            case JpxColorSpecificationMethod.RestrictedIcc:
            case JpxColorSpecificationMethod.AnyIcc:
            {
                if (specification.IccProfile != null)
                {
                    colorSpace = GetIccColorSpace(specification.IccProfile, channelCount);
                }

                break;
            }
            default:
            {
                break;
            }
        }

        if (colorSpace == null || colorSpace.Components != channelCount)
        {
            return null;
        }

        return colorSpace;
    }

    /// <summary>
    /// Returns the color space of a supported enumerated color space, or <see langword="null"/>.
    /// </summary>
    private static PdfColorSpaceConverter? GetEnumeratedColorSpace(JpxEnumeratedColorSpace enumeratedColorSpace)
    {
        switch (enumeratedColorSpace)
        {
            case JpxEnumeratedColorSpace.Cmyk:
            {
                return PdfDeviceCmykColorSpaceConverter.Instance;
            }
            case JpxEnumeratedColorSpace.StandardRgb:
            case JpxEnumeratedColorSpace.StandardYcc:
            {
                return PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case JpxEnumeratedColorSpace.Grayscale:
            {
                return PdfDeviceGrayColorSpaceConverter.Instance;
            }
            default:
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Returns the ICCBased color space of <paramref name="profile"/>, or <see langword="null"/> when the profile cannot
    /// be read or has another number of channels than <paramref name="channelCount"/>.
    /// </summary>
    private static PdfIccColorSpaceConverter? GetIccColorSpace(byte[] profile, int channelCount)
    {
        PdfIccColorSpaceConverter colorSpace = new(channelCount, alternate: null, profile, range: null, metadata: null);

        if (colorSpace.Profile == null || colorSpace.Profile.ChannelsCount != channelCount)
        {
            return null;
        }

        return colorSpace;
    }

    /// <summary>
    /// The tiles one tile reader decodes into the image cache, the selection dropping those outside the selected region;
    /// the reader is created on the first tile the cache does not hold and dropped with the selection, the working
    /// memory of each tile rented from the memory pool.
    /// </summary>
    private sealed class JpxTileSource
    {
        private readonly PdfImageDecoder _decoder;
        private readonly PdfDecodedImageCache _cache;
        private readonly PdfMemoryPool _memoryPool;
        private readonly int _plane;
        private readonly JpxAllocator _allocator;
        private JpxHeader? _header;
        private JpxDecodingParameters _parameters;
        private JpxTileReader? _reader;

        public JpxTileSource(int plane, PdfImageDecoder decoder, PdfDecodedImageCache cache, PdfMemoryPool memoryPool)
        {
            _decoder = decoder;
            _cache = cache;
            _memoryPool = memoryPool;
            _plane = plane;
            _allocator = new JpxAllocator(memoryPool, (int)PdfMemoryCategory.ImageDecoding);
        }

        /// <summary>
        /// Gets the tiles of the layout, or <see langword="null"/> before one is set.
        /// </summary>
        public PdfImageTileSelection? Tiles { get; private set; }

        /// <summary>
        /// Reads tiles of the codestream of <paramref name="header"/> with <paramref name="parameters"/> from now on,
        /// dropping the tiles of the previous layout.
        /// </summary>
        public void SetLayout(JpxHeader header, in JpxDecodingParameters parameters, PdfColorSpaceConverter colorSpace, PdfRange[]? decode)
        {
            JpxTileLayout layout = new(header, parameters);
            PdfIntegerSize size = new(layout.Width, layout.Height);
            PdfImageSampleInfo samples = new(size, parameters.DescaleFactor, layout.BitsPerComponent, layout.ComponentCount, colorSpace, decode);
            PdfTileInfo grid = new(layout.TileColumnStarts, layout.TileRowStarts, new PdfIntegerSize(layout.TileWidth, layout.TileHeight));

            Tiles?.Clear();
            _header = header;
            _parameters = parameters;
            _reader = null;
            Tiles = new PdfImageTileSelection(_decoder, _cache, _memoryPool, _plane, samples, grid);
        }

        /// <summary>
        /// Decodes the tile at <paramref name="tileIndex"/> of <paramref name="tiles"/> from
        /// <paramref name="codestream"/> into the image cache.
        /// </summary>
        public void DecodeTile(PdfImageTileSelection tiles, int tileIndex, in ReadOnlyMemory<byte> codestream, IPdfExecutionObserver? observer)
        {
            if (_header == null)
            {
                throw new InvalidOperationException("No layout is set.");
            }

            if (_reader == null)
            {
                _reader = new JpxTileReader(_header, codestream, _allocator, _parameters);
            }

            PdfIntegerRectangle bounds = tiles.Grid.GetTilePosition(tileIndex);
            Span<byte> tile = tiles.GetTileForWriting(tileIndex);

            try
            {
                _reader.ReadTile(tileIndex, tile, tiles.Samples.GetRowStride(bounds.Width), 0, new JpxObserver(observer));
            }
            catch
            {
                tiles.Remove(tileIndex);
                throw;
            }

            tiles.Complete(tileIndex);
        }

        public void Clear()
        {
            Tiles?.Clear();
            _reader = null;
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

        /// <inheritdoc />
        public ArraySegment<byte> Segment => _block.Segment;

        /// <inheritdoc />
        public int Length => _block.Length;

        /// <inheritdoc />
        public Span<byte> Span => _block.Span;

        public void Dispose() => _block.Dispose();
    }
}
