using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Shading;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The converted colors of a shading function of one input along a parameter from 0 to 1, evaluated at the device
/// resolution the parameter runs across: one entry per device pixel, or several per pixel when the function is
/// filtered, with the running sums of the entries the filter averages.
/// </summary>
internal sealed class SnapGradientRamp : IDisposable
{
    public const int MaximumEntryCount = 16384;

    private const int FilteredEntriesPerPixel = 4;

    private readonly PdfMemoryBlock _colors;
    private readonly PdfMemoryBlock? _sums;
    private readonly int _componentCount;
    private readonly int _entryCount;
    private readonly float _lastEntry;
    private readonly float _halfSpanScale;

    /// <summary>
    /// Initializes a ramp of <paramref name="function"/> over <paramref name="domain"/>, which the parameter runs
    /// across in <paramref name="deviceLength"/> device pixels, filtered when <paramref name="antiAlias"/> is set, its
    /// buffers rented from <paramref name="memoryPool"/>. <paramref name="filterWidth"/> is the range of t every pixel
    /// spans when it is the same across the shading: the entries are then filtered over it once, and
    /// <see cref="CopyColor"/> takes a width of 0; null when the width varies per pixel.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public SnapGradientRamp(
        PdfShadingFunction function,
        in PdfRange domain,
        float deviceLength,
        bool antiAlias,
        float? filterWidth,
        SnapColorConverter converter,
        int componentCount,
        PdfMemoryPool memoryPool)
    {
        int entriesPerPixel = antiAlias ? FilteredEntriesPerPixel : 1;
        float intervalCount = MathF.Min(MaximumEntryCount - 1, MathF.Ceiling(deviceLength * entriesPerPixel));

        _componentCount = componentCount;
        _entryCount = Math.Max(1, (int)intervalCount) + 1;
        _lastEntry = _entryCount - 1;
        _halfSpanScale = _lastEntry / 2;
        _colors = memoryPool.Rent(_entryCount * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

        int sourceComponentCount = Math.Max(function.ComponentCount, converter.SourceComponentCount);
        using PdfMemoryBlock componentsBlock = memoryPool.Rent(Math.Max(1, sourceComponentCount) * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        Span<float> components = MemoryMarshal.Cast<byte, float>(componentsBlock.Span);
        Span<float> colors = MemoryMarshal.Cast<byte, float>(_colors.Span);

        components.Clear();

        for (int entry = 0; entry < _entryCount; entry++)
        {
            function.Evaluate(domain.Denormalize(entry / (float)(_entryCount - 1)), components);
            converter.Convert(ref components[0], ref colors[entry * componentCount]);
        }

        if (antiAlias)
        {
            PdfMemoryBlock sumsBlock = memoryPool.Rent((_entryCount + 1) * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
            Span<float> sums = MemoryMarshal.Cast<byte, float>(sumsBlock.Span);

            sums.Slice(0, componentCount).Clear();

            for (int index = 0; index < _entryCount * componentCount; index++)
            {
                sums[index + componentCount] = sums[index] + colors[index];
            }

            if (filterWidth == null)
            {
                _sums = sumsBlock;
            }
            else
            {
                FilterEntries(sums, colors, filterWidth.Value * _halfSpanScale);
                sumsBlock.Dispose();
            }
        }
    }

    /// <summary>
    /// Writes the color at <paramref name="t"/>, clamped to 0 to 1, averaged over the <paramref name="width"/> of t a
    /// pixel spans when the ramp is filtered.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public void CopyColor(float t, float width, in Span<float> destination)
    {
        float position = MathF.Max(0, MathF.Min(1, t)) * _lastEntry;
        float halfSpan = width * _halfSpanScale;

        if (_sums != null && halfSpan >= 0.5f)
        {
            int lastEntry = _entryCount - 1;
            var first = (int)MathF.Max(0, MathF.Min(lastEntry, MathF.Round(position - halfSpan)));
            var last = (int)MathF.Max(0, MathF.Min(lastEntry, MathF.Round(position + halfSpan)));
            ReadOnlySpan<float> sums = MemoryMarshal.Cast<byte, float>(_sums.Value.Span);
            float inverseCount = 1f / (last - first + 1);

            for (int component = 0; component < _componentCount; component++)
            {
                float sum = sums[((last + 1) * _componentCount) + component] - sums[(first * _componentCount) + component];
                destination[component] = sum * inverseCount;
            }
        }
        else
        {
            var entry = (int)(position + 0.5f);
            MemoryMarshal.Cast<byte, float>(_colors.Span).Slice(entry * _componentCount, _componentCount).CopyTo(destination);
        }
    }

    /// <summary>
    /// Replaces each entry of <paramref name="colors"/> by the average of the entries within
    /// <paramref name="halfSpan"/> of it, read from their running <paramref name="sums"/>.
    /// </summary>
    private void FilterEntries(in ReadOnlySpan<float> sums, in Span<float> colors, float halfSpan)
    {
        if (halfSpan < 0.5f)
        {
            return;
        }

        int lastEntry = _entryCount - 1;

        for (int entry = 0; entry < _entryCount; entry++)
        {
            var first = (int)MathF.Max(0, MathF.Min(lastEntry, MathF.Round(entry - halfSpan)));
            var last = (int)MathF.Max(0, MathF.Min(lastEntry, MathF.Round(entry + halfSpan)));
            float inverseCount = 1f / (last - first + 1);

            for (int component = 0; component < _componentCount; component++)
            {
                float sum = sums[((last + 1) * _componentCount) + component] - sums[(first * _componentCount) + component];
                colors[(entry * _componentCount) + component] = sum * inverseCount;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _colors.Dispose();
        _sums?.Dispose();
    }
}
