using Microsoft.Extensions.Logging;
using PdfPixel.Ccitt;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Imaging.Decoding;

internal sealed class CcittImageDecoder : PdfImageDecoder
{
    private readonly PdfColorSpaceConverter _colorSpaceConverter;

    private ReadOnlyMemory<byte>? _data;
    private PdfImageSampleInfo? _sampleInfo;

    public CcittImageDecoder(PdfImage image)
        : base(image)
    {
        _colorSpaceConverter = image.ColorSpace
            ?? PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);
    }

    protected override PdfDecodedImageCache DecodedCache => Image.Document.ImageCache.WholeImages;

    public override PdfImageDecodeInfo SelectTiles(in PdfIntegerSize targetSize, PdfRectangle? region, int tileSize, IPdfExecutionObserver? observer)
    {
        PdfImageSampleInfo sampleInfo = EnsureSampleInfo(tileSize);

        if (_data == null)
        {
            _data = DecodedCache.AcquireDecoded(Image, PdfImageCacheKey.WholeImage);
        }

        if (_data == null)
        {
            int rowStride = PdfImageTileSelection.GetRowStride(sampleInfo, sampleInfo.Grid.ImageSize.Width);
            PdfMemoryBlock data = DecodeBitmap(sampleInfo.Grid.ImageSize, rowStride, observer);

            _data = data.Memory;
            DecodedCache.PutDecoded(Image, PdfImageCacheKey.WholeImage, data);
        }

        return new PdfImageDecodeInfo(sampleInfo, null);
    }

    public override PdfImageTile? GetTile(int tileIndex, IPdfExecutionObserver? observer)
    {
        if (_sampleInfo == null || _data == null)
        {
            throw new InvalidOperationException("No tiles are selected.");
        }

        int rowStride = PdfImageTileSelection.GetRowStride(_sampleInfo, _sampleInfo.Grid.ImageSize.Width);

        return CreateBitmapTile(_sampleInfo, _data.Value, rowStride, tileIndex);
    }

    protected override void DropTiles()
    {
        if (_data != null)
        {
            DecodedCache.ReleaseDecoded(Image, PdfImageCacheKey.WholeImage);
            _data = null;
        }
    }

    protected override long GetCacheCapacity(PdfImageCacheParameters cacheParameters) => cacheParameters.WholeImageCacheCapacity;

    private PdfImageSampleInfo EnsureSampleInfo(int tileSize)
    {
        if (_sampleInfo == null || !HasTileSize(_sampleInfo, tileSize))
        {
            var parameters = Image.DecodeParameters as PdfCcittFaxDecodeParameters;
            int columns = parameters?.Columns ?? Image.Width;
            int rows = parameters?.Rows ?? Image.Height;

            _sampleInfo = new PdfImageSampleInfo(CreateGrid(new PdfIntegerSize(columns, rows), tileSize), descaleFactor: 1, Image.BitsPerComponent, 1, _colorSpaceConverter);
        }

        return _sampleInfo;
    }

    private PdfMemoryBlock DecodeBitmap(in PdfIntegerSize size, int rowStride, IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlock encodedBlock = Image.Stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        ReadOnlyMemory<byte> encodedData = encodedBlock.Memory;

        if (encodedData.IsEmpty)
        {
            throw new InvalidOperationException($"CCITT image data is empty (Reference={Image.Reference}).");
        }

        var parameters = Image.DecodeParameters as PdfCcittFaxDecodeParameters;
        int k = parameters?.CompressionScheme ?? 0;
        bool endOfLine = parameters?.EndOfLine ?? false;
        bool byteAlign = parameters?.EncodedByteAlign ?? false;
        bool blackIs1 = parameters?.BlackIs1 ?? false;
        bool endOfBlock = parameters?.EndOfBlock ?? true;
        int rows = size.Height;

        CcittRowDecoder rowDecoder = new(encodedData, size.Width, rows, blackIs1, k, endOfLine, byteAlign, endOfBlock);
        PdfMemoryBlock data = Image.Document.MemoryPool.Rent(rowStride * rows, (int)PdfMemoryCategory.WholeImages);
        Span<byte> samples = data.Memory.Span;
        int decodedRowCount = 0;

        samples.Clear();

        try
        {
            while (decodedRowCount < rows
                && rowDecoder.DecodeNextRow(samples.Slice(decodedRowCount * rowStride, rowStride)))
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
            Logger.LogWarning("CCITT row decoder ended early at image row {Row} (Reference={Reference}).", decodedRowCount, Image.Reference);
        }

        return data;
    }
}
