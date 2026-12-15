using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Jbig2;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

internal sealed class Jbig2ImageDecoder : PdfBitmapImageDecoder
{
    public Jbig2ImageDecoder(PdfImage image)
        : base(image)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// JBIG2 marks black with 1, the samples with 0.
    /// </remarks>
    protected override bool IsBitmapComplemented => true;

    protected override PdfIntegerSize GetSampleSize() => new(Image.Width, Image.Height);

    /// <summary>
    /// Decodes the page into a block.
    /// </summary>
    protected override PdfMemoryBlock DecodeBitmap(PdfImageSampleInfo samples, IPdfExecutionObserver? observer)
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
        PdfMemoryBlock bitmap = Image.Document.MemoryPool.Rent(page.Stride * page.Height, (int)PdfMemoryCategory.WholeImages);

        try
        {
            Jbig2Bitmap target = new(page.Width, page.Height, bitmap.Memory);
            Jbig2Allocator allocator = new(Image.Document.MemoryPool, (int)PdfMemoryCategory.ImageDecoding);
            pageDecoder.Decode(page, imageData.Span, target, allocator, globalCache, new Jbig2Observer(observer));
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }

        return bitmap;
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
