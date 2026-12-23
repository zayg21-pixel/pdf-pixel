using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Extensions of <see cref="IPdfColorTransform"/>.
/// </summary>
public static class PdfColorTransformExtensions
{
    /// <summary>
    /// Converts a single color.
    /// </summary>
    /// <param name="transform">The transform to apply.</param>
    /// <param name="components">The components to convert, at least <see cref="IPdfColorTransform.InputComponentCount"/>.</param>
    /// <param name="output">Receives the converted components, at least <see cref="IPdfColorTransform.OutputComponentCount"/>.</param>
    public static void Transform(this IPdfColorTransform transform, in ReadOnlySpan<float> components, in Span<float> output)
    {
        if (transform == null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        Span<Vector4> buffer = stackalloc Vector4[1];

        transform.Transform(
            ref MemoryMarshal.GetReference(components),
            transform.InputComponentCount,
            ref MemoryMarshal.GetReference(output),
            transform.OutputComponentCount,
            count: 1,
            buffer);
    }
}
