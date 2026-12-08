using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Overprinting in the transparent imaging model (ISO 32000-2 11.7.4) on premultiplied color (P = α·C): the components
/// an element keeps take the backdrop seen through it as their source color.
/// </summary>
internal static class SnapOverprintCompositing
{
    /// <summary>
    /// Writes the source color of every pixel with each kept component replaced by Cs′ = (1 − αb)·Cs + αb·Cb, which is
    /// (1 − αb)·Cs + Pb on the premultiplied <paramref name="backdrops"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ComputeOverprintColors(in SnapSourceRow row, in ReadOnlySpan<float> backdrops, in Span<float> colors, int componentCount)
    {
        int pixelStride = componentCount + 1;
        int colorStep = row.Color.Step * componentCount;
        ulong keptComponents = row.KeptComponents;
        ref float backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float sourceColor = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < row.Count; index++)
        {
            float sourceWeight = 1 - Unsafe.Add(ref backdrop, componentCount);

            for (int component = 0; component < componentCount; component++)
            {
                float value = Unsafe.Add(ref sourceColor, component);

                if ((keptComponents & (1ul << component)) != 0)
                {
                    value = (sourceWeight * value) + Unsafe.Add(ref backdrop, component);
                }

                Unsafe.Add(ref color, component) = value;
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelStride);
            sourceColor = ref Unsafe.Add(ref sourceColor, colorStep);
            color = ref Unsafe.Add(ref color, componentCount);
        }
    }
}
