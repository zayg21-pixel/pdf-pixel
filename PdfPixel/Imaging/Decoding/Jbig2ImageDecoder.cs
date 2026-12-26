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
        ReadOnlySpan<byte> imageData = imageBlock.Span;

        if (imageData.IsEmpty)
        {
            throw new InvalidOperationException($"JBIG2 image data is empty (Reference={Image.Reference}).");
        }

        Jbig2SegmentCache? globalCache = ResolveGlobalsCache();
        Jbig2PageDecoder pageDecoder = new();
        Jbig2Page page = pageDecoder.ReadPage(imageData, Image.Width, Image.Height);
        PdfMemoryBlock bitmap = Image.Document.MemoryPool.Rent(page.Stride * page.Height, (int)PdfMemoryCategory.WholeImages);

        try
        {
            ArraySegment<byte> bitmapRows = bitmap.Segment;
            using Jbig2Bitmap target = new(page.Width, page.Height, in bitmapRows);
            Jbig2Allocator allocator = new(Image.Document.MemoryPool, (int)PdfMemoryCategory.ImageDecoding);
            pageDecoder.Decode(page, imageData, target, allocator, globalCache, new Jbig2Observer(observer));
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
        if (decodeParameters?.Jbig2Globals == null)
        {
            return null;
        }

        if (decodeParameters.Jbig2GlobalsReference == null)
        {
            return DecodeGlobalsCache(decodeParameters.Jbig2Globals);
        }

        return Image.Document.ObjectCache.GetOrCreate(decodeParameters.Jbig2GlobalsReference, DecodeGlobalsObject, requiresStream: true);
    }

    private static Jbig2SegmentCache? DecodeGlobalsObject(PdfObject globalsObject) => DecodeGlobalsCache(globalsObject.Stream);

    private static Jbig2SegmentCache? DecodeGlobalsCache(PdfObjectStream globals)
    {
        using PdfMemoryBlock globalsBlock = globals.DecodeAsMemory((int)PdfMemoryCategory.Resources);
        if (globalsBlock.Length == 0)
        {
            return null;
        }

        Jbig2PageDecoder pageDecoder = new();

        return pageDecoder.DecodeGlobalCache(globalsBlock.Span);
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

        /// <inheritdoc />
        public ArraySegment<byte> Segment => _block.Segment;

        /// <inheritdoc />
        public int Length => _block.Length;

        /// <inheritdoc />
        public Span<byte> Span => _block.Span;

        public void Dispose() => _block.Dispose();
    }
}
