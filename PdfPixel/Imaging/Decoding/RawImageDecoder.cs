using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Decodes the samples of an image stored as is, reading its decoded stream row by row.
/// </summary>
internal sealed class RawImageDecoder : PdfRowImageDecoder
{
    private readonly PdfObjectStream _stream;

    private PdfImageSampleInfo? _sampleInfo;
    private Stream? _dataStream;
#if NETSTANDARD2_0
    private byte[] _readBuffer = Array.Empty<byte>();
#endif

    public RawImageDecoder(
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
    protected override int? AlphaChannel => null;

    /// <inheritdoc />
    protected override PdfImageSampleInfo SelectDecodedSamples(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer)
    {
        if (_sampleInfo == null)
        {
            PdfColorSpaceConverter colorSpace = ResolveColorSpace(dataColorSpace: null);
            PdfIntegerSize size = new(Width, Height);

            _sampleInfo = new PdfImageSampleInfo(size, descaleFactor: 1, BitsPerComponent, colorSpace.Components, colorSpace, Decode);
        }

        return _sampleInfo;
    }

    /// <inheritdoc />
    public override void BeginRows(PdfImageSampleInfo samples, IReadOnlyList<PdfIntegerRectangle> regions, IPdfExecutionObserver? observer)
    {
        _dataStream = _stream.OpenDecodedStream();
#if NETSTANDARD2_0
        _readBuffer = new byte[samples.GetRowStride(samples.Size.Width)];
#endif
    }

    /// <inheritdoc />
    public override bool TryReadRow(in Span<byte> destination, IPdfExecutionObserver? observer)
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
    public override void EndRows()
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
