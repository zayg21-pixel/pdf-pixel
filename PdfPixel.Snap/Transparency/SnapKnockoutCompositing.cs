using PdfPixel.Snap.Painting;
using System;
using System.Numerics;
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
    public static void ComposeKnockoutIsolated(in SnapSourceRow row, in Span<float> results, int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                ComposeKnockoutIsolated<SnapOneComponentLayout>(row, results);
                break;
            }
            case 3:
            {
                ComposeKnockoutIsolated<SnapThreeComponentLayout>(row, results);
                break;
            }
            case 4:
            {
                ComposeKnockoutIsolated<SnapFourComponentLayout>(row, results);
                break;
            }
            default:
            {
                ComposeKnockoutIsolatedComponents(row, results, componentCount);
                break;
            }
        }
    }

    /// <summary>
    /// Composites an element in a non-isolated knockout group: P′ = (1 − fs)·P + (fs − αs)·P₀ + αs·S,
    /// α′ = (1 − fs)·α + (fs − αs)·α₀ + αs and αg′ = (1 − fs)·αg + αs.
    /// </summary>
    public static void ComposeKnockout(
        in SnapSourceRow row,
        in SnapRowValues sourceTerms,
        in ReadOnlySpan<float> backdrops,
        in Span<float> results,
        in Span<float> groupAlphas,
        int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                ComposeKnockout<SnapOneComponentLayout>(row, sourceTerms, backdrops, results, groupAlphas);
                break;
            }
            case 3:
            {
                ComposeKnockout<SnapThreeComponentLayout>(row, sourceTerms, backdrops, results, groupAlphas);
                break;
            }
            case 4:
            {
                ComposeKnockout<SnapFourComponentLayout>(row, sourceTerms, backdrops, results, groupAlphas);
                break;
            }
            default:
            {
                ComposeKnockoutComponents(row, sourceTerms, backdrops, results, groupAlphas, componentCount);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeKnockoutIsolated<TLayout>(in SnapSourceRow row, in Span<float> results)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int componentCount = layout.ComponentCount;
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
                Vector4 value = (layout.LoadPixelColor(ref result) * keep) + (layout.LoadColor(ref color) * sourceAlpha);
                float resultAlpha = (keep * Unsafe.Add(ref result, componentCount)) + sourceAlpha;

                layout.StorePixel(ref result, value, resultAlpha);
            }

            result = ref Unsafe.Add(ref result, pixelStride);
            color = ref Unsafe.Add(ref color, colorStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeKnockout<TLayout>(
        in SnapSourceRow row,
        in SnapRowValues sourceTerms,
        in ReadOnlySpan<float> backdrops,
        in Span<float> results,
        in Span<float> groupAlphas)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int componentCount = layout.ComponentCount;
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
                Vector4 value = (layout.LoadPixelColor(ref result) * keep)
                    + (layout.LoadPixelColor(ref backdrop) * backdropWeight)
                    + (layout.LoadColor(ref term) * sourceAlpha);
                float alphaBackdropTerm = backdropWeight * Unsafe.Add(ref backdrop, componentCount);
                float resultAlpha = (keep * Unsafe.Add(ref result, componentCount)) + alphaBackdropTerm + sourceAlpha;

                layout.StorePixel(ref result, value, resultAlpha);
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

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeKnockoutIsolatedComponents(in SnapSourceRow row, in Span<float> results, int componentCount)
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

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeKnockoutComponents(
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
