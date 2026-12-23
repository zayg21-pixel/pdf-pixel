using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Writes each tint into the target component that its colorant names, discarding the tints of no component, and a
/// tint of 0 into every other target component.
/// </summary>
internal sealed class PdfColorantColorTransform : IPdfColorTransform
{
    private readonly PdfColorantComponent[] _components;

    public PdfColorantColorTransform(PdfColorantMapping mapping, int targetComponentCount)
    {
        if (mapping == null)
        {
            throw new ArgumentNullException(nameof(mapping));
        }

        _components = [.. mapping.Components];
        InputComponentCount = mapping.SourceComponentCount;
        OutputComponentCount = targetComponentCount;
    }

    /// <inheritdoc />
    public int InputComponentCount { get; }

    /// <inheritdoc />
    public int OutputComponentCount { get; }

    /// <inheritdoc />
    public void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer)
    {
        for (int index = 0; index < count; index++)
        {
            Unsafe.InitBlockUnaligned(ref Unsafe.As<float, byte>(ref output), 0, (uint)(OutputComponentCount * sizeof(float)));

            foreach (PdfColorantComponent component in _components)
            {
                Unsafe.Add(ref output, component.TargetComponent) = Unsafe.Add(ref input, component.SourceComponent);
            }

            input = ref Unsafe.Add(ref input, inputStride);
            output = ref Unsafe.Add(ref output, outputStride);
        }
    }
}
