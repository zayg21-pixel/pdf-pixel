using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Decodes the samples of an image stored as is, reading its decoded stream row by row.
/// </summary>
internal sealed class RawImageDecoder : PdfRowImageDecoder
{
    private readonly PdfColorSpaceConverter _colorSpaceConverter;

    private PdfImageSampleInfo? _sampleInfo;
    private Stream? _dataStream;
#if NETSTANDARD2_0
    private byte[] _readBuffer = Array.Empty<byte>();
#endif

    public RawImageDecoder(PdfImage image)
        : base(image)
    {
        PdfColorSpaceType defaultColorSpace = (image.BitsPerComponent == 1)
            ? PdfColorSpaceType.DeviceGray
            : PdfColorSpaceType.DeviceRGB;

        _colorSpaceConverter = image.ColorSpace
            ?? PdfColorSpaceResolver.ResolveDeviceConverter(defaultColorSpace);
    }

    /// <inheritdoc />
    protected override PdfImageSampleInfo SelectSamples(in PdfIntegerSize targetSize, int tileSize, IPdfExecutionObserver? observer)
    {
        if (_sampleInfo == null || !HasTileSize(_sampleInfo, tileSize))
        {
            int componentCount = (Image.HasImageMask) ? 1 : _colorSpaceConverter.Components;

            _sampleInfo = new PdfImageSampleInfo(CreateGrid(new PdfIntegerSize(Image.Width, Image.Height), tileSize), descaleFactor: 1, Image.BitsPerComponent, componentCount, _colorSpaceConverter);
        }

        return _sampleInfo;
    }

    /// <inheritdoc />
    protected override void BeginRows(PdfImageSampleInfo samples, IReadOnlyList<PdfIntegerRectangle> regions, IPdfExecutionObserver? observer)
    {
        // TODO: [HIGH] whole implementation here is useless bug, RAW images can be enormous, but decoding is cheap, we do NEVER want to cache them fully. Streaming alone changes nothing: the whole region is copied into tiles at once and kept in the tile cache until the page's batch ends (Manual mode), so issue17190_1 still rents 520 MB. Tile mode (SNAP-TODO 1.3): tiles handed out forward, empty outside the region; raw decodes per band internally with the stream kept open, one band alive, never caching its tiles.
        _dataStream = Image.Stream.OpenDecodedStream();
#if NETSTANDARD2_0
        _readBuffer = new byte[PdfImageTileSelection.GetRowStride(samples, samples.Grid.ImageSize.Width)];
#endif
    }

    /// <inheritdoc />
    protected override bool TryReadRow(in Span<byte> destination, IPdfExecutionObserver? observer)
    {
        if (_dataStream == null)
        {
            return false;
        }

        int bytesRead = 0;

        while (bytesRead < destination.Length)
        {
            int read = ReadInto(_dataStream, destination.Slice(bytesRead));

            if (read == 0)
            {
                return false;
            }

            bytesRead += read;
        }

        return true;
    }

    /// <inheritdoc />
    protected override void EndRows()
    {
        _dataStream?.Dispose();
        _dataStream = null;
#if NETSTANDARD2_0
        _readBuffer = Array.Empty<byte>();
#endif
    }

    /// <summary>
    /// Reads the next decoded bytes of <paramref name="dataStream"/> into <paramref name="destination"/>; returns how
    /// many were read.
    /// </summary>
#if NETSTANDARD2_0
    private int ReadInto(Stream dataStream, in Span<byte> destination)
    {
        int read = dataStream.Read(_readBuffer, 0, Math.Min(destination.Length, _readBuffer.Length));

        _readBuffer.AsSpan(0, read).CopyTo(destination);

        return read;
    }
#else
    private static int ReadInto(Stream dataStream, in Span<byte> destination) => dataStream.Read(destination);
#endif
}
