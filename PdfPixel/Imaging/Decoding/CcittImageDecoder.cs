using Microsoft.Extensions.Logging;
using PdfPixel.Ccitt;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Imaging.Decoding;

internal sealed class CcittImageDecoder : PdfBitmapImageDecoder
{
    public CcittImageDecoder(IPdfImage image, ILoggerFactory loggerFactory, PdfMemoryPool memoryPool, PdfImageCache imageCache)
        : base(image, loggerFactory, memoryPool, imageCache)
    {
    }

    protected override PdfIntegerSize GetSampleSize()
    {
        PdfCcittFaxDecodeParameters? parameters = GetDecodeParameters<PdfCcittFaxDecodeParameters>();
        int columns = parameters?.Columns ?? Image.Width;
        int rows = parameters?.Rows ?? Image.Height;

        return new PdfIntegerSize(columns, rows);
    }

    protected override PdfMemoryBlock DecodeBitmap(PdfImageSampleInfo samples, IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlock encodedBlock = Image.Stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        ReadOnlyMemory<byte> encodedData = encodedBlock.Segment;

        if (encodedData.IsEmpty)
        {
            throw new InvalidOperationException($"CCITT image data is empty ({Image}).");
        }

        PdfCcittFaxDecodeParameters? parameters = GetDecodeParameters<PdfCcittFaxDecodeParameters>();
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
            Logger.LogWarning("CCITT row decoder ended early at image row {Row} ({Image}).", decodedRowCount, Image);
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
