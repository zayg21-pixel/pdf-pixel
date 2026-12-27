using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using System;
using System.Linq;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// Reads the pixels of an image an application holds in memory, at their stored size; nothing is decoded or cached.
/// </summary>
internal sealed class PdfCanvasSamplesDecoder : PdfImageDecoder
{
    private readonly PdfImageSamples _samples;
    private readonly PdfImageDecodeInfo _decodeInfo;

    /// <summary>
    /// Initializes a decoder of <paramref name="samples"/>, which hold every component of <paramref name="colorSpace"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The samples are empty or floats, or their channels are not those of <paramref name="colorSpace"/>.</exception>
    public PdfCanvasSamplesDecoder(
        PdfImageSamples samples,
        PdfColorSpaceConverter colorSpace,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache)
        : base(samples.Width, samples.Height, samples.BitsPerComponent, colorSpace, decode: null, loggerFactory, memoryPool, imageCache.Tiles)
    {
        ValidateSamples(samples, colorSpace);

        int channelCount = samples.Channels.Count;
        var colorChannels = new int[colorSpace.Components];
        var alphaChannels = new int[1];

        for (int channelIndex = 0; channelIndex < channelCount; channelIndex++)
        {
            int? componentIndex = samples.Channels[channelIndex].ComponentIndex;

            if (componentIndex == null)
            {
                alphaChannels[0] = channelIndex;
            }
            else
            {
                colorChannels[componentIndex.Value] = channelIndex;
            }
        }

        PdfIntegerSize size = new(samples.Width, samples.Height);
        PdfImageSampleInfo colors = new(size, descaleFactor: 1, samples.BitsPerComponent, colorChannels.Length, colorSpace, decode: null, colorChannels, channelCount);
        PdfImageSampleInfo? alpha = null;

        if (samples.HasAlpha)
        {
            MaskKind = (samples.IsPremultiplied) ? PdfImageMaskKind.PremultipliedSoftMaskInData : PdfImageMaskKind.SoftMaskInData;
            alpha = new PdfImageSampleInfo(
                size,
                descaleFactor: 1,
                samples.BitsPerComponent,
                alphaChannels.Length,
                PdfDeviceGrayColorSpaceConverter.Instance,
                decode: null,
                alphaChannels,
                channelCount);
        }

        _samples = samples;
        _decodeInfo = new PdfImageDecodeInfo(colors, alpha);
    }

    /// <summary>
    /// Gets how the alpha channel of the samples, when they have one, masks their colors.
    /// </summary>
    public PdfImageMaskKind MaskKind { get; }

    /// <inheritdoc />
    protected override PdfImageDecodeInfo SelectSamplesCore(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
        => _decodeInfo;

    /// <inheritdoc />
    protected override IPdfImageRowReader CreateRowReaderCore(
        PdfImageSampleInfo samples,
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        return new PdfImageBitmapRowReader(_samples.Memory, _samples.RowBytes, samples, invertsSamples, window, memoryPool, memoryCategory);
    }

    private static void ValidateSamples(PdfImageSamples samples, PdfColorSpaceConverter colorSpace)
    {
        if (samples.Width == 0 || samples.Height == 0)
        {
            throw new ArgumentException("The samples hold no pixels.", nameof(samples));
        }

        if (samples.Format != PdfImageSampleFormat.Integer)
        {
            throw new ArgumentException("The samples must be integers.", nameof(samples));
        }

        int alphaChannelCount = (samples.HasAlpha) ? 1 : 0;

        if (samples.Channels.Count != colorSpace.Components + alphaChannelCount)
        {
            throw new ArgumentException("The samples must hold each component of the color space once.", nameof(samples));
        }

        for (int component = 0; component < colorSpace.Components; component++)
        {
            if (!samples.Channels.Contains(PdfImageChannel.Component(component)))
            {
                throw new ArgumentException("The samples must hold each component of the color space once.", nameof(samples));
            }
        }
    }
}
