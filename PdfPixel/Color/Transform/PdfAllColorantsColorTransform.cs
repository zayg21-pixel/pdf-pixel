using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Writes the tint of the All colorant into every target component, complemented when the target is additive
/// (ISO 32000-2 8.6.6.4).
/// </summary>
internal sealed class PdfAllColorantsColorTransform : IPdfColorTransform
{
    private readonly bool _isSubtractive;

    /// <summary>
    /// Initializes a transform into <paramref name="targetComponentCount"/> components, tints when
    /// <paramref name="isSubtractive"/> is set, otherwise additive values.
    /// </summary>
    public PdfAllColorantsColorTransform(int targetComponentCount, bool isSubtractive)
    {
        OutputComponentCount = targetComponentCount;
        _isSubtractive = isSubtractive;
    }

    /// <inheritdoc />
    public int InputComponentCount => 1;

    /// <inheritdoc />
    public int OutputComponentCount { get; }

    /// <inheritdoc />
    public void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer)
    {
        for (int index = 0; index < count; index++)
        {
            float value = input;

            if (!_isSubtractive)
            {
                value = 1 - value;
            }

            for (int component = 0; component < OutputComponentCount; component++)
            {
                Unsafe.Add(ref output, component) = value;
            }

            input = ref Unsafe.Add(ref input, inputStride);
            output = ref Unsafe.Add(ref output, outputStride);
        }
    }
}
