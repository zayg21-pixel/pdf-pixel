using PdfPixel.Color.ColorSpace;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Looks up a palette index and returns the palette color converted by the transform of the palette's
/// base color space. An index outside the palette selects the nearest valid color.
/// </summary>
public sealed class PdfPaletteColorTransform : IPdfColorTransform
{
    private readonly int _highestIndex;
    private readonly float[] _colors;
    private readonly uint _colorByteCount;

    /// <summary>
    /// Initializes a transform looking up colors of <paramref name="palette"/>.
    /// </summary>
    /// <param name="palette">Palette the indexes select from.</param>
    /// <param name="baseTransform">Transform of the palette's base color space.</param>
    public PdfPaletteColorTransform(PdfPalette palette, IPdfColorTransform baseTransform)
    {
        if (palette == null)
        {
            throw new ArgumentNullException(nameof(palette));
        }

        if (baseTransform == null)
        {
            throw new ArgumentNullException(nameof(baseTransform));
        }

        if (baseTransform.InputComponentCount != palette.BaseColorSpace.Components)
        {
            throw new ArgumentException("The base transform must read the components of the palette's base color space.", nameof(baseTransform));
        }

        _highestIndex = palette.HighestIndex;
        OutputComponentCount = baseTransform.OutputComponentCount;
        int colorCount = _highestIndex + 1;
        _colors = new float[colorCount * OutputComponentCount];
        _colorByteCount = (uint)(OutputComponentCount * sizeof(float));

        int baseComponentCount = Math.Max(1, baseTransform.InputComponentCount);
        var baseColors = new float[colorCount * baseComponentCount];

        for (int index = 0; index < colorCount; index++)
        {
            ReadOnlySpan<float> components = palette.GetColor(index).Components.Span;

            components.Slice(0, Math.Min(components.Length, baseComponentCount)).CopyTo(baseColors.AsSpan(index * baseComponentCount));
        }

        baseTransform.Transform(
            ref MemoryMarshal.GetReference(baseColors.AsSpan()),
            baseComponentCount,
            ref MemoryMarshal.GetReference(_colors.AsSpan()),
            OutputComponentCount,
            colorCount,
            new Vector4[colorCount]);
    }

    /// <inheritdoc />
    public int InputComponentCount => 1;

    /// <inheritdoc />
    public int OutputComponentCount { get; }

    /// <inheritdoc />
    public void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer)
    {
        ref float colors = ref MemoryMarshal.GetReference(_colors.AsSpan());

        for (int index = 0; index < count; index++)
        {
            var paletteIndex = (int)(input + 0.5f);
            paletteIndex = Math.Max(0, Math.Min(_highestIndex, paletteIndex));

            ref float color = ref Unsafe.Add(ref colors, paletteIndex * OutputComponentCount);
            Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref output), ref Unsafe.As<float, byte>(ref color), _colorByteCount);

            input = ref Unsafe.Add(ref input, inputStride);
            output = ref Unsafe.Add(ref output, outputStride);
        }
    }
}
