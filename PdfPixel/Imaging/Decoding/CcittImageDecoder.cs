using Microsoft.Extensions.Logging;
using PdfPixel.Ccitt;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Imaging.Decoding;

internal sealed class CcittImageDecoder : PdfBitmapImageDecoder
{
    private readonly PdfObjectStream _stream;

    public CcittImageDecoder(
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

    protected override PdfIntegerSize GetSampleSize()
    {
        PdfCcittFaxDecodeParameters? parameters = _stream.GetDecodeParameters<PdfCcittFaxDecodeParameters>();
        int columns = parameters?.Columns ?? Width;
        int rows = parameters?.Rows ?? Height;

        return new PdfIntegerSize(columns, rows);
    }

    protected override PdfMemoryBlock DecodeBitmap(PdfImageSampleInfo samples, IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlock encodedBlock = _stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        ReadOnlyMemory<byte> encodedData = encodedBlock.Segment;

        if (encodedData.IsEmpty)
        {
            throw new InvalidOperationException("CCITT image data is empty.");
        }

        PdfCcittFaxDecodeParameters? parameters = _stream.GetDecodeParameters<PdfCcittFaxDecodeParameters>();
        int k = GetK(parameters?.CompressionScheme ?? PdfCcittCompressionScheme.Group3OneDimensional);
        bool endOfLine = parameters?.EndOfLine ?? false;
        bool byteAlign = parameters?.EncodedByteAlign ?? false;
        bool blackIs1 = parameters?.BlackIs1 ?? false;
        bool endOfBlock = parameters?.EndOfBlock ?? true;
        PdfIntegerSize size = samples.Size;
        int rows = size.Height;
        int rowStride = samples.GetRowStride(size.Width);

        CcittRowDecoder rowDecoder = new(encodedData, size.Width, rows, blackIs1, k, endOfLine, byteAlign, endOfBlock);
        PdfMemoryBlock data = MemoryPool.Rent(rowStride * rows, (int)PdfMemoryCategory.WholeImages);
        Span<byte> bitmap = data.Span;
        int decodedRowCount = 0;

        bitmap.Clear();

        try
        {
            while (decodedRowCount < rows
                && rowDecoder.DecodeNextRow(bitmap.Slice(decodedRowCount * rowStride, rowStride)))
            {
                decodedRowCount++;
                observer?.Notify();
            }
        }
        catch
        {
            data.Dispose();
            throw;
        }

        if (decodedRowCount < rows)
        {
            Logger.LogWarning("CCITT row decoder ended early at image row {Row}.", decodedRowCount);
        }

        return data;
    }

    /// <summary>
    /// Returns the K parameter of the row decoder for <paramref name="compressionScheme"/>, of which only the sign counts.
    /// </summary>
    private static int GetK(PdfCcittCompressionScheme compressionScheme)
    {
        return compressionScheme switch
        {
            PdfCcittCompressionScheme.Group3OneDimensional => 0,
            PdfCcittCompressionScheme.Group3TwoDimensional => 1,
            PdfCcittCompressionScheme.Group4 => -1,
            _ => throw new ArgumentOutOfRangeException(nameof(compressionScheme), compressionScheme, "The compression scheme is not valid.")
        };
    }
}
