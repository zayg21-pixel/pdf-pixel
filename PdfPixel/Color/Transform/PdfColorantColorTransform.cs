using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Writes each tint into the target component that its colorant names, discarding the tints of no component, and a
/// tint of 0 into every other target component.
/// </summary>
internal sealed class PdfColorantColorTransform : IPdfColorTransform
{
    private readonly PdfColorantMapping _mapping;

    public PdfColorantColorTransform(PdfColorantMapping mapping, int targetComponentCount)
    {
        _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
        OutputComponentCount = targetComponentCount;
    }

    /// <inheritdoc />
    public int InputComponentCount => _mapping.SourceComponentCount;

    /// <inheritdoc />
    public int OutputComponentCount { get; }

    /// <inheritdoc />
    public void Transform(ref float input, ref float output)
    {
        Unsafe.InitBlockUnaligned(ref Unsafe.As<float, byte>(ref output), 0, (uint)(OutputComponentCount * sizeof(float)));

        foreach (PdfColorantComponent component in _mapping.Components)
        {
            Unsafe.Add(ref output, component.TargetComponent) = Unsafe.Add(ref input, component.SourceComponent);
        }
    }
}
