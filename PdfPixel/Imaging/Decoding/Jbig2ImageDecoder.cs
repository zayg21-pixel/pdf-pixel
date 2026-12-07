using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Jbig2;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging.Decoding;

internal sealed class Jbig2ImageDecoder : PdfImageDecoder
{
    private readonly PdfColorSpaceConverter _colorSpaceConverter;

    private ReadOnlyMemory<byte>? _samples;
    private int _rowStride;
    private PdfImageSampleInfo? _sampleInfo;

    public Jbig2ImageDecoder(PdfImage image)
        : base(image)
    {
        _colorSpaceConverter = image.ColorSpace
            ?? PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);
    }

    protected override PdfDecodedImageCache DecodedCache => Image.Document.ImageCache.WholeImages;

    public override PdfImageDecodeInfo SelectTiles(in PdfIntegerSize targetSize, PdfRectangle? region, int tileSize, IPdfExecutionObserver? observer)
    {
        PdfImageSampleInfo sampleInfo = EnsureSampleInfo(tileSize);

        if (_samples == null)
        {
            _samples = DecodedCache.AcquireDecoded(Image, PdfImageCacheKey.WholeImage);
        }

        if (_samples == null)
        {
            _samples = DecodeSamples(observer);
        }

        return new PdfImageDecodeInfo(sampleInfo, null);
    }

    public override PdfImageTile? GetTile(int tileIndex, IPdfExecutionObserver? observer)
    {
        if (_sampleInfo == null || _samples == null)
        {
            throw new InvalidOperationException("No tiles are selected.");
        }

        return CreateBitmapTile(_sampleInfo, _samples.Value, _rowStride, tileIndex);
    }

    protected override void DropTiles()
    {
        if (_samples != null)
        {
            DecodedCache.ReleaseDecoded(Image, PdfImageCacheKey.WholeImage);
            _samples = null;
        }
    }

    protected override long GetCacheCapacity(PdfImageCacheParameters cacheParameters) => cacheParameters.WholeImageCacheCapacity;

    private PdfImageSampleInfo EnsureSampleInfo(int tileSize)
    {
        if (_sampleInfo == null || !HasTileSize(_sampleInfo, tileSize))
        {
            _sampleInfo = new PdfImageSampleInfo(CreateGrid(new PdfIntegerSize(Image.Width, Image.Height), tileSize), descaleFactor: 1, Image.BitsPerComponent, 1, _colorSpaceConverter);
        }

        return _sampleInfo;
    }

    /// <summary>
    /// Decodes the page into a block and puts its rows, every bit inverted, into the cache.
    /// </summary>
    private ReadOnlyMemory<byte> DecodeSamples(IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlock imageBlock = Image.Stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        ReadOnlyMemory<byte> imageData = imageBlock.Memory;

        if (imageData.IsEmpty)
        {
            throw new InvalidOperationException($"JBIG2 image data is empty (Reference={Image.Reference}).");
        }

        Jbig2SegmentCache? globalCache = ResolveGlobalsCache();
        Jbig2PageDecoder pageDecoder = new();
        Jbig2Page page = pageDecoder.ReadPage(imageData.Span, Image.Width, Image.Height);
        PdfMemoryBlock samples = Image.Document.MemoryPool.Rent(page.Stride * page.Height, (int)PdfMemoryCategory.WholeImages);

        try
        {
            Jbig2Bitmap target = new(page.Width, page.Height, samples.Memory);
            Jbig2Allocator allocator = new(Image.Document.MemoryPool, (int)PdfMemoryCategory.ImageDecoding);
            pageDecoder.Decode(page, imageData.Span, target, allocator, globalCache, new Jbig2Observer(observer));
        }
        catch
        {
            samples.Dispose();
            throw;
        }

        Invert(samples.Memory.Span);

        _rowStride = page.Stride;
        DecodedCache.PutDecoded(Image, PdfImageCacheKey.WholeImage, samples);

        return samples.Memory;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Invert(in Span<byte> buffer)
    {
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = (byte)~buffer[i];
        }
    }

    private Jbig2SegmentCache? ResolveGlobalsCache()
    {
        var decodeParameters = Image.DecodeParameters as PdfJbig2DecodeParameters;
        if (decodeParameters == null)
        {
            return null;
        }

        return Image.Document.ObjectCache.GetOrCreate(decodeParameters.Jbig2GlobalsReference, DecodeGlobalsCache, requiresStream: true);
    }

    private static Jbig2SegmentCache? DecodeGlobalsCache(PdfObject globalsObject)
    {
        using PdfMemoryBlock globalsBlock = globalsObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
        ReadOnlyMemory<byte> globalsData = globalsBlock.Memory;
        if (globalsData.IsEmpty)
        {
            return null;
        }

        Jbig2PageDecoder pageDecoder = new();

        return pageDecoder.DecodeGlobalCache(globalsData.Span);
    }

    private sealed class Jbig2Observer : IJbig2ExecutionObserver
    {
        private readonly IPdfExecutionObserver? _pdfObserver;

        public Jbig2Observer(IPdfExecutionObserver? pdfObserver) => _pdfObserver = pdfObserver;

        public void Notify() => _pdfObserver?.Notify();
    }

    private sealed class Jbig2Allocator : IJbig2MemoryAllocator
    {
        private readonly PdfMemoryPool _pool;
        private readonly int _category;

        public Jbig2Allocator(PdfMemoryPool pool, int category)
        {
            _pool = pool;
            _category = category;
        }

        public IJbig2Memory Rent(int length) => new Jbig2Memory(_pool.Rent(length, _category));
    }

    private sealed class Jbig2Memory : IJbig2Memory
    {
        private readonly PdfMemoryBlock _block;

        public Jbig2Memory(in PdfMemoryBlock block) => _block = block;

        public Memory<byte> Memory => _block.Memory;

        public void Dispose() => _block.Dispose();
    }
}
