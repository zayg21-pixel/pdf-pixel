using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Compositing one element into a non-knockout group (ISO 32000-2 11.4.8) on premultiplied color (P = α·C).
/// </summary>
internal static class SnapElementCompositing
{
    /// <summary>
    /// Composites an element with Normal over the group's result and adds its shape to the group's, fg′ = fg ∪ fs.
    /// </summary>
    public static void ComposeElement(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes, int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                ComposeElement<SnapOneComponentLayout>(row, results, groupShapes, componentCount);
                break;
            }
            case 3:
            {
                ComposeElement<SnapThreeComponentLayout>(row, results, groupShapes, componentCount);
                break;
            }
            case 4:
            {
                ComposeElement<SnapFourComponentLayout>(row, results, groupShapes, componentCount);
                break;
            }
            default:
            {
                ComposeElement<SnapComponentsLayout>(row, results, groupShapes, componentCount);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeElement<TLayout>(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes, int componentCount)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int pixelStride = componentCount + 1;
        ref float pixel = ref MemoryMarshal.GetReference(results);
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int colorStep = row.Color.Step * componentCount;
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            if (coverage > 0)
            {
                float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                layout.ComposeOpaque(ref pixel, ref color, componentCount, sourceAlpha);
            }

            pixel = ref Unsafe.Add(ref pixel, pixelStride);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            color = ref Unsafe.Add(ref color, colorStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

    /// <summary>
    /// Sets the pixels of <paramref name="results"/> to the colors of <paramref name="row"/>, with alpha 1.
    /// </summary>
    public static void CopyOpaque(in SnapSourceRow row, in Span<float> results, int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                CopyOpaque<SnapOneComponentLayout>(row, results, componentCount);
                break;
            }
            case 3:
            {
                CopyOpaque<SnapThreeComponentLayout>(row, results, componentCount);
                break;
            }
            case 4:
            {
                CopyOpaque<SnapFourComponentLayout>(row, results, componentCount);
                break;
            }
            default:
            {
                CopyOpaque<SnapComponentsLayout>(row, results, componentCount);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void CopyOpaque<TLayout>(in SnapSourceRow row, in Span<float> results, int componentCount)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int chunkCount = layout.GetChunkCount(componentCount);
        int pixelStride = componentCount + 1;
        int colorStep = row.Color.Step * componentCount;
        int count = row.Count;
        ref float pixel = ref MemoryMarshal.GetReference(results);
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);

        for (int index = 0; index < count; index++)
        {
            for (int chunk = 0; chunk < chunkCount; chunk++)
            {
                layout.StorePixel(ref pixel, componentCount, chunk, layout.LoadColor(ref color, componentCount, chunk), 1f);
            }

            pixel = ref Unsafe.Add(ref pixel, pixelStride);
            color = ref Unsafe.Add(ref color, colorStep);
        }
    }

    /// <summary>
    /// Composites an element in a non-knockout group: P′ = (1 − αs)·P + αs·S and α′ = (1 − αs)·α + αs.
    /// </summary>
    public static void ComposeOverResult(
        in SnapSourceRow row,
        in SnapRowValues sourceTerms,
        in Span<float> results,
        int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                ComposeOverResult<SnapOneComponentLayout>(row, sourceTerms, results, componentCount);
                break;
            }
            case 3:
            {
                ComposeOverResult<SnapThreeComponentLayout>(row, sourceTerms, results, componentCount);
                break;
            }
            case 4:
            {
                ComposeOverResult<SnapFourComponentLayout>(row, sourceTerms, results, componentCount);
                break;
            }
            default:
            {
                ComposeOverResult<SnapComponentsLayout>(row, sourceTerms, results, componentCount);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeOverResult<TLayout>(in SnapSourceRow row, in SnapRowValues sourceTerms, in Span<float> results, int componentCount)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int chunkCount = layout.GetChunkCount(componentCount);
        int pixelStride = componentCount + 1;
        int termStep = sourceTerms.Step * componentCount;
        ref float result = ref MemoryMarshal.GetReference(results);
        ref float term = ref MemoryMarshal.GetReference(sourceTerms.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int coverageStep = row.Coverage.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);

            if (sourceAlpha > 0)
            {
                float keep = 1 - sourceAlpha;
                float resultAlpha = (keep * Unsafe.Add(ref result, componentCount)) + sourceAlpha;

                for (int chunk = 0; chunk < chunkCount; chunk++)
                {
                    Vector4 color = (layout.LoadPixelColor(ref result, componentCount, chunk) * keep)
                        + (layout.LoadColor(ref term, componentCount, chunk) * sourceAlpha);

                    layout.StorePixel(ref result, componentCount, chunk, color, resultAlpha);
                }
            }

            result = ref Unsafe.Add(ref result, pixelStride);
            term = ref Unsafe.Add(ref term, termStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

    /// <summary>
    /// Writes the source term S = (1 − αb)·Cs + αb·B(Cb, Cs) of every covered pixel, for a blend mode other than Normal.
    /// </summary>
    public static void ComputeSourceTerms(
        PdfBlendMode blendMode,
        in SnapSourceRow row,
        in ReadOnlySpan<float> backdrops,
        in Span<float> backdropColors,
        in Span<float> sourceTerms,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                ComputeSourceTerms<SnapOneComponentLayout>(blendMode, row, backdrops, backdropColors, sourceTerms, colorSpace, componentCount);
                break;
            }
            case 3:
            {
                ComputeSourceTerms<SnapThreeComponentLayout>(blendMode, row, backdrops, backdropColors, sourceTerms, colorSpace, componentCount);
                break;
            }
            case 4:
            {
                ComputeSourceTerms<SnapFourComponentLayout>(blendMode, row, backdrops, backdropColors, sourceTerms, colorSpace, componentCount);
                break;
            }
            default:
            {
                ComputeSourceTerms<SnapComponentsLayout>(blendMode, row, backdrops, backdropColors, sourceTerms, colorSpace, componentCount);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComputeSourceTerms<TLayout>(
        PdfBlendMode blendMode,
        in SnapSourceRow row,
        in ReadOnlySpan<float> backdrops,
        in Span<float> backdropColors,
        in Span<float> sourceTerms,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
        where TLayout : struct, ISnapComponentLayout
    {
        TLayout layout = default;
        int chunkCount = layout.GetChunkCount(componentCount);
        int pixelStride = componentCount + 1;
        int count = row.Count;
        ref float backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float backdropColor = ref MemoryMarshal.GetReference(backdropColors);

        for (int index = 0; index < count; index++)
        {
            float backdropAlpha = Unsafe.Add(ref backdrop, componentCount);
            float inverseAlpha = (backdropAlpha > 0) ? 1 / backdropAlpha : 0;

            for (int chunk = 0; chunk < chunkCount; chunk++)
            {
                layout.StoreColor(ref backdropColor, componentCount, chunk, layout.LoadPixelColor(ref backdrop, componentCount, chunk) * inverseAlpha);
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelStride);
            backdropColor = ref Unsafe.Add(ref backdropColor, componentCount);
        }

        SnapBlendFunctions.BlendRow(blendMode, backdropColors, row.Color, row.Coverage, sourceTerms, colorSpace, componentCount);

        int colorStep = row.Color.Step * componentCount;
        backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float term = ref MemoryMarshal.GetReference(sourceTerms);
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        int coverageStep = row.Coverage.Step;

        for (int index = 0; index < count; index++)
        {
            if (coverage > 0)
            {
                float backdropAlpha = Unsafe.Add(ref backdrop, componentCount);
                float sourceWeight = 1 - backdropAlpha;

                for (int chunk = 0; chunk < chunkCount; chunk++)
                {
                    Vector4 value = (layout.LoadColor(ref color, componentCount, chunk) * sourceWeight)
                        + (layout.LoadColor(ref term, componentCount, chunk) * backdropAlpha);

                    layout.StoreColor(ref term, componentCount, chunk, value);
                }
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelStride);
            term = ref Unsafe.Add(ref term, componentCount);
            color = ref Unsafe.Add(ref color, colorStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
        }
    }

    /// <summary>
    /// Adds the element's shape to the group's: fg′ = fg ∪ fs.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void AccumulateShapes(in SnapSourceRow row, in Span<float> groupShapes)
    {
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));

            groupShape = ref Unsafe.Add(ref groupShape, 1);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

    /// <summary>
    /// Adds the element's alpha to the group alpha in a non-knockout group: αg′ = αg ∪ αs.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void AccumulateGroupAlphas(in SnapSourceRow row, in Span<float> groupAlphas)
    {
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int coverageStep = row.Coverage.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            groupAlpha = SnapCompositing.Union(groupAlpha, row.GetSourceAlpha(coverage, alpha, mask));

            groupAlpha = ref Unsafe.Add(ref groupAlpha, 1);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }
}
