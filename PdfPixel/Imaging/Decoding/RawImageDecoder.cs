using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using System;
using System.IO;

namespace PdfPixel.Imaging.Decoding;

internal class RawImageDecoder : PdfImageDecoder
{
    private readonly PdfColorSpaceConverter _colorSpaceConverter;

    private PdfImageSampleInfo? _sampleInfo;
    private ReadOnlyMemory<byte>? _data;

    public RawImageDecoder(PdfImage image)
        : base(image)
    {
        PdfColorSpaceType defaultColorSpace = (image.BitsPerComponent == 1)
            ? PdfColorSpaceType.DeviceGray
            : PdfColorSpaceType.DeviceRGB;

        _colorSpaceConverter = image.ColorSpace
            ?? PdfColorSpaceResolver.ResolveDeviceConverter(defaultColorSpace);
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
            int? dataLength = PdfImage.ComputeRawDataLength(Image.Width, Image.Height, sampleInfo.BitsPerComponent, sampleInfo.ComponentCount);
            PdfMemoryBlock data = ReadData(dataLength, observer);
            // TODO: [HIGH] whole implementation here is useless bug, RAW images can be enormous, but decoding is cheap, we do NEVER want to cache them fully, moreover to do never want to store fully decoded image in memory ALONGSIDE with tiles
            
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

        int rowStride = PdfImageTileSelection.GetRowStride(_sampleInfo, Image.Width);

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
            int componentCount = (Image.HasImageMask) ? 1 : _colorSpaceConverter.Components;

            _sampleInfo = new PdfImageSampleInfo(CreateGrid(new PdfIntegerSize(Image.Width, Image.Height), tileSize), descaleFactor: 1, Image.BitsPerComponent, componentCount, _colorSpaceConverter);
        }

        return _sampleInfo;
    }

    private PdfMemoryBlock ReadData(int? length, IPdfExecutionObserver? observer)
    {
        PdfMemoryBlock data = Image.Stream.DecodeAsMemory((int)PdfMemoryCategory.WholeImages, length, observer);

        if (length != null && data.Memory.Length < length.Value)
        {
            data.Dispose();
            throw new EndOfStreamException("Premature end of raw stream at image row");
        }

        return data;
    }
}
