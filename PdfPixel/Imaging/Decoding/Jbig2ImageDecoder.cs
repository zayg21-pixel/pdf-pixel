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

namespace PdfPixel.Imaging.Decoding;

internal sealed class Jbig2ImageDecoder : PdfBitmapImageDecoder
{
    private readonly PdfObjectStream _stream;

    public Jbig2ImageDecoder(
        PdfObjectStream stream,
        int width,
        int height,
        int bitsPerComponent,
        PdfColorSpaceConverter? colorSpace,
        PdfRange[]? decode,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache)
        : base(width, height, bitsPerComponent, colorSpace, decode, loggerFactory, memoryPool, imageCache)
    {
        _stream = stream;
    }

    /// <inheritdoc />
    /// <remarks>
    /// JBIG2 marks black with 1, the samples with 0.
    /// </remarks>
    protected override bool IsBitmapComplemented => true;

    protected override PdfIntegerSize GetSampleSize() => new(Width, Height);

    /// <summary>
    /// Decodes the page into a block.
    /// </summary>
    protected override PdfMemoryBlock DecodeBitmap(PdfImageSampleInfo samples, IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlock imageBlock = _stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        ReadOnlySpan<byte> imageData = imageBlock.Span;

        if (imageData.IsEmpty)
        {
            throw new InvalidOperationException("JBIG2 image data is empty.");
        }

        Jbig2SegmentCache? globalCache = _stream.GetDecodeParameters<PdfJbig2DecodeParameters>()?.Jbig2Globals?.GetSegments();
        Jbig2PageDecoder pageDecoder = new();
        Jbig2Page page = pageDecoder.ReadPage(imageData, Width, Height);
        PdfMemoryBlock bitmap = MemoryPool.Rent(page.Stride * page.Height, (int)PdfMemoryCategory.WholeImages);

        try
        {
            ArraySegment<byte> bitmapRows = bitmap.Segment;
            using Jbig2Bitmap target = new(page.Width, page.Height, in bitmapRows);
            Jbig2Allocator allocator = new(MemoryPool,(int)PdfMemoryCategory.ImageDecoding);
            pageDecoder.Decode(page, imageData, target, allocator, globalCache, new Jbig2Observer(observer));
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }

        return bitmap;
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
