using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Jpeg;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

internal sealed class JpegImageDecoder : PdfRowImageDecoder
{
    private const int MaxDescaleFactor = 8;

    private readonly PdfObjectStream _stream;

    private PdfMemoryBlock? _encodedData;
    private JpegHeader? _header;
    private PdfImageSampleInfo? _sampleInfo;
    private int _descaleFactor;
    private IJpegDecoder? _jpegRowDecoder;

    public JpegImageDecoder(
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

    protected override PdfImageSampleInfo SelectDecodedSamples(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer)
    {
        JpegHeader header = EnsureHeader(observer);
        PdfColorSpaceConverter colorSpace = ResolveColorSpace(PdfColorSpaceResolver.ResolveDeviceConverter(header.ComponentCount));
        PdfIntegerSize sampleSize = GetSampleSize(header);
        int descaleFactor = SelectDescaleFactor(sampleSize, targetSize, colorSpace, MaxDescaleFactor);

        if (_sampleInfo == null || _descaleFactor != descaleFactor)
        {
            PdfIntegerSize decodedSize = new(Descale(sampleSize.Width, descaleFactor), Descale(sampleSize.Height, descaleFactor));

            _sampleInfo = new PdfImageSampleInfo(decodedSize, descaleFactor, BitsPerComponent, colorSpace.Components, colorSpace, Decode);
            _descaleFactor = descaleFactor;
        }

        return _sampleInfo;
    }

    public override void BeginRows(PdfImageSampleInfo samples, IReadOnlyList<PdfIntegerRectangle> regions, IPdfExecutionObserver? observer)
    {
        JpegHeader header = EnsureHeader(observer);
        List<PdfIntegerRectangle> mappedRegions = MapRegionsToStoredGrid(regions, _descaleFactor);

        _jpegRowDecoder = CreateJpegDecoder(GetEncodedData(observer), header, _descaleFactor, ToJpegRegions(mappedRegions), observer);
    }

    public override bool TryReadRow(in Span<byte> destination, IPdfExecutionObserver? observer)
    {
        if (_jpegRowDecoder == null)
        {
            return false;
        }

        if (!_jpegRowDecoder.TryReadRow(destination))
        {
            throw new InvalidOperationException("JPEG decode failed.");
        }

        return true;
    }

    public override void EndRows() => _jpegRowDecoder = null;

    /// <inheritdoc />
    protected override void DropSamples()
    {
        base.DropSamples();
        _encodedData?.Dispose();
        _encodedData = null;
    }

    /// <summary>
    /// Returns the JPEG data, held until the samples are released.
    /// </summary>
    private ReadOnlyMemory<byte> GetEncodedData(IPdfExecutionObserver? observer)
    {
        if (_encodedData == null)
        {
            _encodedData = _stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        }

        return _encodedData.Value.Segment;
    }

    private JpegHeader EnsureHeader(IPdfExecutionObserver? observer)
    {
        if (_header != null)
        {
            return _header;
        }

        var header = JpegHeader.Parse(GetEncodedData(observer).Span);

        if (header == null || header.ContentOffset < 0)
        {
            throw new InvalidOperationException("JPEG header is invalid.");
        }

        _header = header;

        return header;
    }

    private PdfIntegerSize GetSampleSize(JpegHeader header)
    {
        // The row count is the smaller of the two declared heights. A frame header may carry a
        // placeholder line count — that is what the DNL marker exists for — and rows past the
        // dictionary's height have no entropy-coded data behind them, so decoding up to a larger
        // SOF height yields blank rows and stretches the tile grid over them. The width stays the
        // SOF's, because it is the stride the row decoder writes and the row buffer must hold it.
        int decodedHeight = Math.Min(header.Height, Height);

        return new PdfIntegerSize(header.Width, decodedHeight);
    }

    private IJpegDecoder CreateJpegDecoder(
        in ReadOnlyMemory<byte> encodedData,
        JpegHeader header,
        int descaleFactor,
        IReadOnlyList<JpegRectangle>? regionsOfInterest,
        IPdfExecutionObserver? observer)
    {
        JpegDecoderOptions decoderOptions = new()
        {
            YccMode = GetYccMode(header),
            InvertCmykColors = false,
            DescaleFactor = descaleFactor,
            RegionsOfInterest = regionsOfInterest
        };

        return JpegDecoderFactory.Create(header, encodedData, decoderOptions, new JpegObserver(observer));
    }

    /// <summary>
    /// Returns the transform of the APP14 marker when <paramref name="header"/> has one, otherwise the one /ColorTransform
    /// specifies, 1 for three components and 0 for any other count by default (ISO 32000-2 Table 13).
    /// </summary>
    private JpegYccMode GetYccMode(JpegHeader header)
    {
        if (header.HasAdobeApp14)
        {
            return JpegYccMode.Default;
        }
        else if (_stream.GetDecodeParameters<PdfDctDecodeParameters>()?.ColorTransform is PdfDctColorTransform colorTransform)
        {
            return (colorTransform == PdfDctColorTransform.None) ? JpegYccMode.NoYcc : JpegYccMode.ForceYcc;
        }
        else
        {
            return (header.ComponentCount == 3) ? JpegYccMode.ForceYcc : JpegYccMode.NoYcc;
        }
    }

    private static List<JpegRectangle>? ToJpegRegions(List<PdfIntegerRectangle>? regionsOfInterest)
    {
        if (regionsOfInterest == null)
        {
            return null;
        }

        List<JpegRectangle> jpegRegionsOfInterest = new(regionsOfInterest.Count);
        for (int index = 0; index < regionsOfInterest.Count; index++)
        {
            PdfIntegerRectangle region = regionsOfInterest[index];
            jpegRegionsOfInterest.Add(new JpegRectangle(region.Left, region.Top, region.Width, region.Height));
        }

        return jpegRegionsOfInterest;
    }

    private sealed class JpegObserver : IJpegExecutionObserver
    {
        private readonly IPdfExecutionObserver? _pdfObserver;

        public JpegObserver(IPdfExecutionObserver? pdfObserver) => _pdfObserver = pdfObserver;

        public void Notify() => _pdfObserver?.Notify();
    }
}
