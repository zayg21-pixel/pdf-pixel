using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Compositing one element into a non-knockout group (ISO 32000-2 11.4.8) on premultiplied color (P = α·C): the
/// Normal source-over reduction P′ = (1 − αs)·P + αs·Cs, each pixel composited as one vector, the general formula with
/// a source term for the other blend modes, and the group shape and alpha the element adds to.
/// </summary>
internal static class SnapElementCompositing
{
    /// <summary>
    /// Composites an element with Normal over the group's result and adds its shape to the group's, fg′ = fg ∪ fs.
    /// </summary>
    public static void ComposeElement(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes, PdfColorSpaceConverter colorSpace, int componentCount)
    {
        if (componentCount != colorSpace.Components)
        {
            ComposeOverResult(row, row.Color, results, componentCount);

            if (!groupShapes.IsEmpty)
            {
                AccumulateShapes(row, groupShapes);
            }
        }
        else
        {
            switch (colorSpace.GetBlendingColorModel())
            {
                case SnapBlendingColorModel.Gray:
                {
                    ComposeElementGray(row, results, groupShapes);
                    break;
                }
                case SnapBlendingColorModel.Rgb:
                {
                    ComposeElementRgb(row, results, groupShapes);
                    break;
                }
                default:
                {
                    ComposeElementCmyk(row, results, groupShapes);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Composites an element in a non-knockout group: P′ = (1 − αs)·P + αs·S and α′ = (1 − αs)·α + αs.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ComposeOverResult(
        in SnapSourceRow row,
        in SnapRowValues sourceTerms,
        in Span<float> results,
        int componentCount)
    {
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

                for (int component = 0; component < componentCount; component++)
                {
                    ref float value = ref Unsafe.Add(ref result, component);
                    value = (keep * value) + (sourceAlpha * Unsafe.Add(ref term, component));
                }

                ref float resultAlpha = ref Unsafe.Add(ref result, componentCount);
                resultAlpha = (keep * resultAlpha) + sourceAlpha;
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
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ComputeSourceTerms(
        PdfBlendMode blendMode,
        in SnapSourceRow row,
        in ReadOnlySpan<float> backdrops,
        in Span<float> backdropColors,
        in Span<float> sourceTerms,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
    {
        int pixelStride = componentCount + 1;
        int count = row.Count;
        ref float backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float backdropColor = ref MemoryMarshal.GetReference(backdropColors);

        for (int index = 0; index < count; index++)
        {
            float backdropAlpha = Unsafe.Add(ref backdrop, componentCount);
            float inverseAlpha = (backdropAlpha > 0) ? 1 / backdropAlpha : 0;

            for (int component = 0; component < componentCount; component++)
            {
                Unsafe.Add(ref backdropColor, component) = Unsafe.Add(ref backdrop, component) * inverseAlpha;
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

                for (int component = 0; component < componentCount; component++)
                {
                    ref float value = ref Unsafe.Add(ref term, component);
                    value = (sourceWeight * Unsafe.Add(ref color, component)) + (backdropAlpha * value);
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

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeElementGray(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes)
    {
        ref Vector2 pixel = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector2>(results));
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int colorStep = row.Color.Step;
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

                pixel = SnapCompositing.ComposeOpaque(pixel, new Vector2(color, 1f), sourceAlpha);
            }

            pixel = ref Unsafe.Add(ref pixel, 1);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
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
    private static void ComposeElementRgb(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes)
    {
        ref Vector4 pixel = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector4>(results));
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int colorStep = row.Color.Step * SnapCompositing.RgbComponentCount;
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            if (coverage > 0)
            {
                float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);
                Vector4 source = new(color, Unsafe.Add(ref color, 1), Unsafe.Add(ref color, 2), 1f);

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                pixel = SnapCompositing.ComposeOpaque(pixel, source, sourceAlpha);
            }

            pixel = ref Unsafe.Add(ref pixel, 1);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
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
    private static void ComposeElementCmyk(in SnapSourceRow row, in Span<float> results, in Span<float> groupShapes)
    {
        ref float pixel = ref MemoryMarshal.GetReference(results);
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float color = ref MemoryMarshal.GetReference(row.Color.Values);
        ref float coverage = ref MemoryMarshal.GetReference(row.Coverage.Values);
        ref float shape = ref MemoryMarshal.GetReference(row.Shape.Values);
        ref float alpha = ref MemoryMarshal.GetReference(row.Alpha.Values);
        ref float mask = ref MemoryMarshal.GetReference(row.Mask.Values);
        int colorStep = row.Color.Step * SnapCompositing.CmykComponentCount;
        int coverageStep = row.Coverage.Step;
        int shapeStep = row.Shape.Step;
        int alphaStep = row.Alpha.Step;
        int maskStep = row.Mask.Step;

        for (int index = 0; index < row.Count; index++)
        {
            if (coverage > 0)
            {
                float sourceAlpha = row.GetSourceAlpha(coverage, alpha, mask);
                ref Vector4 pixelColor = ref Unsafe.As<float, Vector4>(ref pixel);
                ref float pixelAlpha = ref Unsafe.Add(ref pixel, SnapCompositing.CmykAlphaOffset);

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                pixelColor = SnapCompositing.ComposeOpaque(pixelColor, Unsafe.As<float, Vector4>(ref color), sourceAlpha);
                pixelAlpha = (pixelAlpha * (1 - sourceAlpha)) + sourceAlpha;
            }

            pixel = ref Unsafe.Add(ref pixel, SnapCompositing.CmykPixelStride);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            color = ref Unsafe.Add(ref color, colorStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }
}
