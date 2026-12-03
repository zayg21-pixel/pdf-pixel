using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// An axial or radial shading's colors along t from 0 to 1, interpolated in the shading's color space and then
/// converted, one entry per device pixel t runs across.
/// </summary>
internal sealed class SnapGradientRamp : IDisposable
{
    public const int MaximumEntryCount = 1024;

    private const int MinimumEntryCount = 2;

    private readonly PdfMemoryBlock _colors;
    private readonly int _componentCount;
    private readonly int _entryCount;

    /// <summary>
    /// Initializes a ramp whose colors are rented from <paramref name="memoryPool"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public SnapGradientRamp(float[] stopColors, int stopComponentCount, float[] stopPositions, float deviceLength, SnapColorConverter converter, int componentCount, PdfMemoryPool memoryPool)
    {
        _componentCount = componentCount;
        _entryCount = (int)Math.Max(MinimumEntryCount, Math.Min(MaximumEntryCount, Math.Ceiling(deviceLength) + 1));
        _colors = memoryPool.Rent(_entryCount * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

        using PdfMemoryBlock componentsBlock = memoryPool.Rent(stopComponentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        Span<float> components = MemoryMarshal.Cast<byte, float>(componentsBlock.Memory.Span);
        Span<float> colors = Colors;
        int stopIndex = 0;

        for (int entry = 0; entry < _entryCount; entry++)
        {
            float t = entry / (float)(_entryCount - 1);

            while (stopIndex < stopPositions.Length - 2 && t > stopPositions[stopIndex + 1])
            {
                stopIndex++;
            }

            int nextIndex = Math.Min(stopIndex + 1, stopPositions.Length - 1);
            float span = stopPositions[nextIndex] - stopPositions[stopIndex];
            float weight = (span > 0) ? Math.Max(0, Math.Min(1, (t - stopPositions[stopIndex]) / span)) : 0;
            ReadOnlySpan<float> start = stopColors.AsSpan(stopIndex * stopComponentCount, stopComponentCount);
            ReadOnlySpan<float> end = stopColors.AsSpan(nextIndex * stopComponentCount, stopComponentCount);

            for (int component = 0; component < components.Length; component++)
            {
                components[component] = start[component] + ((end[component] - start[component]) * weight);
            }

            converter.Convert(ref components[0], ref colors[entry * componentCount]);
        }
    }

    /// <summary>
    /// Gets the converted colors of every entry, one after another.
    /// </summary>
    public Span<float> Colors => MemoryMarshal.Cast<byte, float>(_colors.Memory.Span);

    /// <summary>
    /// Returns where the color at <paramref name="t"/>, clamped to 0 to 1, starts in <see cref="Colors"/>.
    /// </summary>
    public int GetColorOffset(float t)
    {
        float clamped = Math.Max(0, Math.Min(1, t));
        var entry = (int)((clamped * (_entryCount - 1)) + 0.5f);

        return entry * _componentCount;
    }

    /// <inheritdoc />
    public void Dispose() => _colors.Dispose();
}
