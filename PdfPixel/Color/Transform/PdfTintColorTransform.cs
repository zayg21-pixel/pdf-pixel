using PdfPixel.Functions;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps tints through a tint transform function and converts the result by the transform of the
/// alternate color space.
/// </summary>
public sealed class PdfTintColorTransform : IPdfColorTransform
{
    private const int MaximumAlternateComponentCount = 4;

    private readonly PdfFunction _tintTransform;
    private readonly PdfChainedColorTransform _alternateTransform;

    /// <summary>
    /// Initializes a transform mapping the tints <paramref name="tintTransform"/> takes.
    /// </summary>
    /// <param name="tintTransform">Function mapping the tints to the alternate color space, of up to four components.</param>
    /// <param name="alternateTransform">Transform of the alternate color space, taking the outputs of the function.</param>
    public PdfTintColorTransform(PdfFunction tintTransform, PdfChainedColorTransform alternateTransform)
    {
        _tintTransform = tintTransform ?? throw new ArgumentNullException(nameof(tintTransform));
        _alternateTransform = alternateTransform ?? throw new ArgumentNullException(nameof(alternateTransform));

        if (tintTransform.OutputCount > MaximumAlternateComponentCount)
        {
            throw new ArgumentException("The function must return at most four components.", nameof(tintTransform));
        }
    }

    /// <inheritdoc />
    public int InputComponentCount => _tintTransform.InputCount;

    /// <inheritdoc />
    public int OutputComponentCount => _alternateTransform.OutputComponentCount;

    /// <inheritdoc />
    public void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer)
    {
        ref float alternateColors = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<Vector4, float>(buffer.Slice(0, count)));
        ref float alternateColor = ref alternateColors;

        for (int index = 0; index < count; index++)
        {
            _tintTransform.Evaluate(ref input, ref alternateColor);
            alternateColor = ref Unsafe.Add(ref alternateColor, MaximumAlternateComponentCount);
            input = ref Unsafe.Add(ref input, inputStride);
        }

        _alternateTransform.Transform(ref alternateColors, MaximumAlternateComponentCount, ref output, outputStride, count, buffer);
    }
}
