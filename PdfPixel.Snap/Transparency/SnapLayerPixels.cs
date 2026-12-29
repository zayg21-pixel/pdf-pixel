using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The pixels of a layer's result, read and written as runs of premultiplied float components followed by alpha.
/// </summary>
internal sealed class SnapLayerPixels
{
    private const int FloatBitsPerComponent = 32;
    private const int BitsPerByte = 8;

    private readonly PdfImageSamples _samples;
    private readonly int _left;
    private readonly int _top;
    private readonly int _pixelStride;
    private readonly int _samplePixelBytes;
    private readonly PdfImageSamplesConverter? _readConverter;
    private readonly PdfImageSamplesConverter? _writeConverter;
    private float[] _readValues = [];
    private float[] _runValues = [];

    public SnapLayerPixels(PdfImageSamples samples, in PdfIntegerRectangle bounds, SnapLayerGroup group)
    {
        _samples = samples;
        _left = bounds.Left;
        _top = bounds.Top;
        _pixelStride = group.ComponentCount + 1;
        _samplePixelBytes = samples.Channels.Count * samples.BitsPerComponent / BitsPerByte;

        if (!IsNative(samples, group))
        {
            PdfImageSamples layerLayout = new(0, 0, PdfImageSampleFormat.Float, FloatBitsPerComponent, CreateLayerChannels(group), isPremultiplied: true);

            _readConverter = new PdfImageSamplesConverter(samples, layerLayout);
            _writeConverter = new PdfImageSamplesConverter(layerLayout, samples);
        }
    }

    /// <summary>
    /// Returns the run of <paramref name="count"/> pixels from <paramref name="left"/> on row <paramref name="y"/>
    /// to change; dispose it when done.
    /// </summary>
    public SnapLayerRun Open(int y, int left, int count)
    {
        int rowIndex = y - _top;
        int firstPixel = left - _left;

        if (_readConverter == null)
        {
            return new SnapLayerRun(_samples, rowIndex, firstPixel * _pixelStride, count * _pixelStride);
        }
        else
        {
            int valueCount = count * _pixelStride;
            Span<float> values = GetValues(ref _runValues, valueCount);

            _readConverter.Convert(GetSampleRun(rowIndex, firstPixel, count), MemoryMarshal.AsBytes(values));

            return new SnapLayerRun(_runValues, valueCount, this, rowIndex, firstPixel);
        }
    }

    /// <summary>
    /// Returns the run of <paramref name="count"/> pixels from <paramref name="left"/> on row <paramref name="y"/>
    /// to overwrite; dispose it when done. Its values are undefined until written.
    /// </summary>
    public SnapLayerRun Overwrite(int y, int left, int count)
    {
        int rowIndex = y - _top;
        int firstPixel = left - _left;

        if (_readConverter == null)
        {
            return new SnapLayerRun(_samples, rowIndex, firstPixel * _pixelStride, count * _pixelStride);
        }
        else
        {
            int valueCount = count * _pixelStride;

            GetValues(ref _runValues, valueCount);

            return new SnapLayerRun(_runValues, valueCount, this, rowIndex, firstPixel);
        }
    }

    /// <summary>
    /// Sets every pixel of the run of <paramref name="count"/> pixels from <paramref name="left"/> on row
    /// <paramref name="y"/> to <paramref name="pixel"/>, premultiplied float components followed by alpha, converted
    /// once into the samples' layout.
    /// </summary>
    public void Fill(int y, int left, int count, in ReadOnlySpan<float> pixel)
    {
        Span<byte> run = GetSampleRun(y - _top, left - _left, count);

        if (_writeConverter == null)
        {
            MemoryMarshal.AsBytes(pixel).CopyTo(run);
            Replicate(run, _samplePixelBytes);
        }
        else
        {
            _writeConverter.Convert(MemoryMarshal.AsBytes(pixel), run.Slice(0, _samplePixelBytes));
            Replicate(run, _samplePixelBytes);
        }
    }

    /// <summary>
    /// Returns the run of <paramref name="count"/> pixels from <paramref name="left"/> on row <paramref name="y"/>,
    /// valid until the next read.
    /// </summary>
    public ReadOnlySpan<float> Read(int y, int left, int count)
    {
        int rowIndex = y - _top;
        int firstPixel = left - _left;

        if (_readConverter == null)
        {
            ReadOnlySpan<float> row = MemoryMarshal.Cast<byte, float>(_samples.GetRow(rowIndex));

            return row.Slice(firstPixel * _pixelStride, count * _pixelStride);
        }
        else
        {
            Span<float> values = GetValues(ref _readValues, count * _pixelStride);

            _readConverter.Convert(GetSampleRun(rowIndex, firstPixel, count), MemoryMarshal.AsBytes(values));

            return values;
        }
    }

    /// <summary>
    /// Writes <paramref name="values"/>, the converted copy of the pixels from <paramref name="firstPixel"/> on row
    /// <paramref name="rowIndex"/>, back into the samples.
    /// </summary>
    public void WriteBack(in ReadOnlySpan<float> values, int rowIndex, int firstPixel)
        => _writeConverter?.Convert(MemoryMarshal.AsBytes(values), GetSampleRun(rowIndex, firstPixel, values.Length / _pixelStride));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<byte> GetSampleRun(int rowIndex, int firstPixel, int count)
        => _samples.GetRow(rowIndex).Slice(firstPixel * _samplePixelBytes, count * _samplePixelBytes);

    /// <summary>
    /// Copies the first <paramref name="patternLength"/> values of <paramref name="run"/> over the rest of it, doubling
    /// the copied part each step.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void Replicate(in Span<byte> run, int patternLength)
    {
        int filled = patternLength;

        while (filled < run.Length)
        {
            int length = Math.Min(filled, run.Length - filled);
            run.Slice(0, length).CopyTo(run.Slice(filled));
            filled += length;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Span<float> GetValues(ref float[] values, int length)
    {
        if (values.Length < length)
        {
            values = new float[length];
        }

        return values.AsSpan(0, length);
    }

    private static bool IsNative(PdfImageSamples samples, SnapLayerGroup group)
    {
        int componentCount = group.ComponentCount;

        if (samples.Format != PdfImageSampleFormat.Float
            || samples.BitsPerComponent != FloatBitsPerComponent
            || !samples.IsPremultiplied
            || samples.Channels.Count != componentCount + 1)
        {
            return false;
        }

        for (int component = 0; component < componentCount; component++)
        {
            if (samples.Channels[component] != GetLayerChannel(group, component))
            {
                return false;
            }
        }

        return samples.Channels[componentCount].IsAlpha;
    }

    /// <summary>
    /// Returns the channels of the own layout of a layer of <paramref name="group"/>: the components of its color space,
    /// its spot colorants, then alpha.
    /// </summary>
    public static PdfImageChannel[] CreateLayerChannels(SnapLayerGroup group)
    {
        int componentCount = group.ComponentCount;
        var channels = new PdfImageChannel[componentCount + 1];

        for (int component = 0; component < componentCount; component++)
        {
            channels[component] = GetLayerChannel(group, component);
        }

        channels[componentCount] = PdfImageChannel.Alpha;

        return channels;
    }

    private static PdfImageChannel GetLayerChannel(SnapLayerGroup group, int component)
    {
        int processComponentCount = group.ColorSpace.Components;

        if (component < processComponentCount)
        {
            return PdfImageChannel.Component(component);
        }
        else
        {
            return PdfImageChannel.Colorant(group.SpotColorants.Names[component - processComponentCount]);
        }
    }
}
