using PdfPixel.Snap.Painting;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Compositing one element into a knockout group (ISO 32000-2 11.4.8) on premultiplied color (P = α·C): the element
/// replaces, by its shape, what earlier elements painted, over a transparent initial backdrop or the group's own.
/// </summary>
internal static class SnapKnockoutCompositing
{
    /// <summary>
    /// Composites an element in an isolated knockout group, where the blend mode has no effect:
    /// P′ = (1 − fs)·P + αs·Cs and α′ = (1 − fs)·α + αs.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ComposeKnockoutIsolated(in SnapSourceRow row, in Span<float> results, int componentCount)
    {
        int pixelStride = componentCount + 1;
        int colorStep = row.Color.Step * componentCount;
        ref float result = ref MemoryMarshal.GetReference(results);
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            float sourceShape = row.GetSourceShape(coverage, shape, mask);

            if (sourceShape > 0)
            {
                float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);
                float keep = 1 - sourceShape;

                for (int component = 0; component < componentCount; component++)
                {
                    ref float value = ref Unsafe.Add(ref result, component);
                    value = (keep * value) + (sourceAlpha * Unsafe.Add(ref color, component));
                }

                ref float resultAlpha = ref Unsafe.Add(ref result, componentCount);
                resultAlpha = (keep * resultAlpha) + sourceAlpha;
            }

            result = ref Unsafe.Add(ref result, pixelStride);
            color = ref Unsafe.Add(ref color, colorStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

    /// <summary>
    /// Composites an element in a non-isolated knockout group: P′ = (1 − fs)·P + (fs − αs)·P₀ + αs·S,
    /// α′ = (1 − fs)·α + (fs − αs)·α₀ + αs and αg′ = (1 − fs)·αg + αs.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ComposeKnockout(
        in SnapSourceRow row,
        in SnapRowValues sourceTerms,
        in ReadOnlySpan<float> backdrops,
        in Span<float> results,
        in Span<float> groupAlphas,
        int componentCount)
    {
        int pixelStride = componentCount + 1;
        int termStep = sourceTerms.Step * componentCount;
        ref float result = ref MemoryMarshal.GetReference(results);
        ref float backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        ref float term = ref MemoryMarshal.GetReference(sourceTerms.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            float sourceShape = row.GetSourceShape(coverage, shape, mask);

            if (sourceShape > 0)
            {
                float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);
                float keep = 1 - sourceShape;
                float backdropWeight = sourceShape - sourceAlpha;

                for (int component = 0; component < componentCount; component++)
                {
                    ref float value = ref Unsafe.Add(ref result, component);
                    float backdropTerm = backdropWeight * Unsafe.Add(ref backdrop, component);
                    value = (keep * value) + backdropTerm + (sourceAlpha * Unsafe.Add(ref term, component));
                }

                ref float resultAlpha = ref Unsafe.Add(ref result, componentCount);
                float alphaBackdropTerm = backdropWeight * Unsafe.Add(ref backdrop, componentCount);
                resultAlpha = (keep * resultAlpha) + alphaBackdropTerm + sourceAlpha;
                groupAlpha = (keep * groupAlpha) + sourceAlpha;
            }

            result = ref Unsafe.Add(ref result, pixelStride);
            backdrop = ref Unsafe.Add(ref backdrop, pixelStride);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, 1);
            term = ref Unsafe.Add(ref term, termStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }
}
