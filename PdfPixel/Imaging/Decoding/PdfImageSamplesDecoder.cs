using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Serves the colors of <see cref="PdfImageSamples"/> and, when they hold alpha, their alpha, each read whole from
/// memory, drawn with a paint whose color space the samples are in.
/// </summary>
public sealed class PdfImageSamplesDecoder : IPdfImageDecoder
{
    private readonly PdfImageSamples _samples;
    private readonly int[] _componentChannels;
    private readonly int? _alphaChannel;
    private readonly PdfImageSampleInfo _colorInfo;
    private readonly PdfImageSampleInfo? _alphaInfo;
    private ReadOnlyMemory<byte>? _colors;
    private ReadOnlyMemory<byte>? _alpha;

    /// <summary>
    /// Initializes a decoder of <paramref name="samples"/> drawn with <paramref name="paint"/>.
    /// </summary>
    /// <param name="samples">
    /// Integer samples holding each component of the paint's color space once, in any order, and at most one alpha
    /// channel.
    /// </param>
    /// <param name="paint">The paint whose color space the samples are in, composited with its alpha and blend mode.</param>
    /// <param name="interpolate">Whether the samples are interpolated where they are enlarged.</param>
    public PdfImageSamplesDecoder(PdfImageSamples samples, PdfPaint paint, bool interpolate)
    {
        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        _samples = samples ?? throw new ArgumentNullException(nameof(samples));
        Interpolate = interpolate;

        if (samples.Format != PdfImageSampleFormat.Integer)
        {
            throw new NotSupportedException("Only integer samples can be drawn yet.");
        }

        PdfColorSpaceConverter colorSpace = paint.ColorSpace;
        (_componentChannels, _alphaChannel) = GetChannels(samples, colorSpace.Components);

        PdfIntegerSize size = new(samples.Width, samples.Height);

        _colorInfo = new PdfImageSampleInfo(size, descaleFactor: 1, samples.BitsPerComponent, colorSpace.Components, colorSpace);

        if (_alphaChannel != null)
        {
            _alphaInfo = new PdfImageSampleInfo(size, descaleFactor: 1, samples.BitsPerComponent, componentCount: 1, PdfDeviceGrayColorSpaceConverter.Instance);
        }
    }

    /// <inheritdoc />
    public PdfImageMaskKind MaskKind
    {
        get
        {
            if (_alphaChannel == null)
            {
                return PdfImageMaskKind.None;
            }
            else if (_samples.IsPremultiplied)
            {
                return PdfImageMaskKind.PremultipliedSoftMaskInData;
            }
            else
            {
                return PdfImageMaskKind.SoftMaskInData;
            }
        }
    }

    /// <inheritdoc />
    public bool HasImageMask => false;

    /// <inheritdoc />
    public PdfRange[]? Decode => null;

    /// <inheritdoc />
    public bool Interpolate { get; }

    /// <inheritdoc />
    public int[]? ColorKeyMask => null;

    /// <inheritdoc />
    public PdfColor? Matte => null;

    /// <inheritdoc />
    public PdfImageDecodeInfo SelectSamples(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
    {
        if (_colors == null)
        {
            _colors = GetChannelData(_componentChannels);
        }

        if (_alphaChannel != null && _alpha == null)
        {
            _alpha = GetChannelData([_alphaChannel.Value]);
        }

        return new PdfImageDecodeInfo(_colorInfo, _alphaInfo);
    }

    /// <inheritdoc />
    public IPdfImageRowReader CreateRowReader(
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        if (readsAlpha)
        {
            if (_alpha == null || _alphaInfo == null || _alphaChannel == null)
            {
                throw new InvalidOperationException("The selected samples carry no alpha.");
            }

            return new PdfImageBitmapRowReader(_alpha.Value, GetChannelRowStride([_alphaChannel.Value]), _alphaInfo, invertsSamples, window, memoryPool, memoryCategory);
        }
        else
        {
            if (_colors == null)
            {
                throw new InvalidOperationException("No samples are selected.");
            }

            return new PdfImageBitmapRowReader(_colors.Value, GetChannelRowStride(_componentChannels), _colorInfo, invertsSamples, window, memoryPool, memoryCategory);
        }
    }

    /// <inheritdoc />
    public void ReleaseSamples(PdfImageCacheParameters cacheParameters)
    {
    }

    /// <summary>
    /// Returns the channel holding each component, in component order, and the alpha channel, if any.
    /// </summary>
    private static (int[] ComponentChannels, int? AlphaChannel) GetChannels(PdfImageSamples samples, int componentCount)
    {
        IReadOnlyList<PdfImageChannel> channels = samples.Channels;
        var componentChannels = new int[componentCount];
        var foundComponents = new bool[componentCount];
        int? alphaChannel = null;

        for (int channel = 0; channel < channels.Count; channel++)
        {
            int? componentIndex = channels[channel].ComponentIndex;

            if (componentIndex == null && alphaChannel == null)
            {
                alphaChannel = channel;
            }
            else if (componentIndex != null && componentIndex.Value < componentCount && !foundComponents[componentIndex.Value])
            {
                componentChannels[componentIndex.Value] = channel;
                foundComponents[componentIndex.Value] = true;
            }
            else
            {
                throw new ArgumentException("The samples must hold each component of the paint's color space once and at most one alpha channel.", nameof(samples));
            }
        }

        if (Array.IndexOf(foundComponents, false) >= 0)
        {
            throw new ArgumentException("The samples must hold each component of the paint's color space once and at most one alpha channel.", nameof(samples));
        }

        return (componentChannels, alphaChannel);
    }

    /// <summary>
    /// Returns the samples' <paramref name="channels"/>, in that order: the samples themselves when they hold nothing
    /// else, otherwise a copy of those channels, <see cref="GetChannelRowStride"/> bytes per row.
    /// </summary>
    private ReadOnlyMemory<byte> GetChannelData(int[] channels)
    {
        PdfImageSamples samples = _samples;
        int channelCount = samples.Channels.Count;

        if (IsIdentity(channels, channelCount))
        {
            return samples.Memory;
        }

        PdfImageRowChannelMapStep step = CreateChannelMapStep(channels);
        int rowStride = step.GetOutputLength(samples.RowBytes);
        var data = new byte[rowStride * samples.Height];
        ReadOnlySpan<byte> pixels = samples.Pixels;

        for (int row = 0; row < samples.Height; row++)
        {
            step.Process(pixels.Slice(row * samples.RowBytes, samples.RowBytes), data.AsSpan(row * rowStride, rowStride));
        }

        return data;
    }

    /// <summary>
    /// Returns the number of bytes from one row to the next of the data <see cref="GetChannelData"/> returns for
    /// <paramref name="channels"/>.
    /// </summary>
    private int GetChannelRowStride(int[] channels)
    {
        PdfImageSamples samples = _samples;

        if (IsIdentity(channels, samples.Channels.Count))
        {
            return samples.RowBytes;
        }
        else
        {
            return CreateChannelMapStep(channels).GetOutputLength(samples.RowBytes);
        }
    }

    private PdfImageRowChannelMapStep CreateChannelMapStep(int[] channels)
        => new(_samples.Channels.Count, channels, _samples.Format, _samples.BitsPerComponent);

    private static bool IsIdentity(int[] channels, int channelCount)
    {
        if (channels.Length != channelCount)
        {
            return false;
        }

        for (int channel = 0; channel < channels.Length; channel++)
        {
            if (channels[channel] != channel)
            {
                return false;
            }
        }

        return true;
    }
}
