using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Compositing a closed group as one element of its parent (ISO 32000-2 11.4.8) on premultiplied color (P = α·C): the
/// Normal reduction straight from the group's premultiplied result, each pixel composited as one vector, and the
/// group's result read back as an element's color and alpha, its initial backdrop removed and its colors converted to
/// the parent's color space. A result holds per pixel the premultiplied components followed by alpha.
/// </summary>
internal static class SnapGroupCompositing
{
    /// <summary>
    /// Composites a closed group in the target's color space straight from its premultiplied result, with f the
    /// row's coverage × mask × constant alpha: P′ = (1 − f·αg)·P + f·Pg, fg′ = fg ∪ fs, and αg′ = αg ∪ f·αg when
    /// <paramref name="groupAlphas"/> is not empty.
    /// </summary>
    public static void ComposeGroup(
        in SnapSourceRow row,
        in ReadOnlySpan<float> groupResults,
        in Span<float> results,
        in Span<float> groupShapes,
        in Span<float> groupAlphas,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
    {
        if (componentCount != colorSpace.Components)
        {
            ComposeGroupComponents(row, groupResults, results, groupShapes, groupAlphas, componentCount);
        }
        else
        {
            switch (colorSpace.GetBlendingColorModel())
            {
                case SnapBlendingColorModel.Gray:
                {
                    ComposeGroupGray(row, groupResults, results, groupShapes, groupAlphas);
                    break;
                }
                case SnapBlendingColorModel.Rgb:
                {
                    ComposeGroupRgb(row, groupResults, results, groupShapes, groupAlphas);
                    break;
                }
                default:
                {
                    ComposeGroupCmyk(row, groupResults, results, groupShapes, groupAlphas);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Copies <paramref name="count"/> components of each of <paramref name="pixelCount"/> pixels from
    /// <paramref name="sources"/> into <paramref name="destinations"/>.
    /// </summary>
    public static void CopyComponents(
        in ReadOnlySpan<float> sources,
        int sourceStride,
        int sourceFirst,
        in Span<float> destinations,
        int destinationStride,
        int destinationFirst,
        int count,
        int pixelCount)
    {
        for (int index = 0; index < pixelCount; index++)
        {
            sources.Slice((index * sourceStride) + sourceFirst, count).CopyTo(destinations.Slice((index * destinationStride) + destinationFirst, count));
        }
    }

    /// <summary>
    /// Splits a closed group's result into an element's color and alpha: Cs = Pg / αg and αg.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void SplitGroupResult(
        in ReadOnlySpan<float> groupValues,
        in Span<float> sourceColors,
        in Span<float> sourceAlphas,
        int componentCount)
    {
        int pixelStride = componentCount + 1;
        ref float groupValue = ref MemoryMarshal.GetReference(groupValues);
        ref float sourceColor = ref MemoryMarshal.GetReference(sourceColors);
        ref float sourceAlpha = ref MemoryMarshal.GetReference(sourceAlphas);

        for (int index = 0; index < sourceAlphas.Length; index++)
        {
            float groupAlpha = Unsafe.Add(ref groupValue, componentCount);
            float inverseAlpha = (groupAlpha > 0) ? 1 / groupAlpha : 0;

            for (int component = 0; component < componentCount; component++)
            {
                Unsafe.Add(ref sourceColor, component) = Unsafe.Add(ref groupValue, component) * inverseAlpha;
            }

            sourceAlpha = groupAlpha;

            groupValue = ref Unsafe.Add(ref groupValue, pixelStride);
            sourceColor = ref Unsafe.Add(ref sourceColor, componentCount);
            sourceAlpha = ref Unsafe.Add(ref sourceAlpha, 1);
        }
    }

    /// <summary>
    /// Converts a group's split colors into the parent's color space (11.7.2); a transparent pixel gets zero components.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ConvertGroupColors(
        SnapColorConverter converter,
        in Span<float> groupColors,
        int groupComponentCount,
        in ReadOnlySpan<float> alphas,
        in Span<float> colors,
        int componentCount,
        int count)
    {
        var colorByteCount = (uint)(componentCount * sizeof(float));
        ref float groupColor = ref MemoryMarshal.GetReference(groupColors);
        ref float alpha = ref MemoryMarshal.GetReference(alphas);
        ref float color = ref MemoryMarshal.GetReference(colors);
        ref float convertedGroupColor = ref groupColor;
        ref float convertedColor = ref color;
        var hasConvertedColor = false;

        for (int index = 0; index < count; index++)
        {
            if (alpha <= 0)
            {
                Unsafe.InitBlockUnaligned(ref Unsafe.As<float, byte>(ref color), 0, colorByteCount);
            }
            else if (hasConvertedColor && SnapComponents.AreEqual(ref groupColor, ref convertedGroupColor, groupComponentCount))
            {
                Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref convertedColor), colorByteCount);
            }
            else
            {
                converter.Convert(ref groupColor, ref color);
                convertedGroupColor = ref groupColor;
                convertedColor = ref color;
                hasConvertedColor = true;
            }

            groupColor = ref Unsafe.Add(ref groupColor, groupComponentCount);
            alpha = ref Unsafe.Add(ref alpha, 1);
            color = ref Unsafe.Add(ref color, componentCount);
        }
    }

    /// <summary>
    /// Writes a non-isolated group's result with its initial backdrop removed: Pg = Pn − (1 − αg)·P₀, alpha αg.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void FactorOutBackdrop(
        in ReadOnlySpan<float> results,
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> groupAlphas,
        in Span<float> values,
        int componentCount)
    {
        int pixelStride = componentCount + 1;
        ref float result = ref MemoryMarshal.GetReference(results);
        ref float backdrop = ref MemoryMarshal.GetReference(backdrops);
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        ref float value = ref MemoryMarshal.GetReference(values);

        for (int index = 0; index < groupAlphas.Length; index++)
        {
            float backdropWeight = 1 - groupAlpha;

            for (int component = 0; component < componentCount; component++)
            {
                Unsafe.Add(ref value, component) = Unsafe.Add(ref result, component) - (backdropWeight * Unsafe.Add(ref backdrop, component));
            }

            Unsafe.Add(ref value, componentCount) = groupAlpha;

            result = ref Unsafe.Add(ref result, pixelStride);
            backdrop = ref Unsafe.Add(ref backdrop, pixelStride);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, 1);
            value = ref Unsafe.Add(ref value, pixelStride);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeGroupComponents(
        in SnapSourceRow row,
        in ReadOnlySpan<float> groupResults,
        in Span<float> results,
        in Span<float> groupShapes,
        in Span<float> groupAlphas,
        int componentCount)
    {
        int pixelStride = componentCount + 1;
        ref float pixel = ref MemoryMarshal.GetReference(results);
        ref float source = ref MemoryMarshal.GetReference(groupResults);
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        bool keepsGroupAlphas = !groupAlphas.IsEmpty;
        int groupAlphaStep = keepsGroupAlphas ? 1 : 0;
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
            if (coverage > 0)
            {
                float factor = row.GetSourceAlpha(coverage, alpha, mask);
                float sourceAlpha = Unsafe.Add(ref source, componentCount) * factor;
                float keep = 1 - sourceAlpha;

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                if (keepsGroupAlphas)
                {
                    groupAlpha = SnapCompositing.Union(groupAlpha, sourceAlpha);
                }

                for (int component = 0; component < componentCount; component++)
                {
                    ref float value = ref Unsafe.Add(ref pixel, component);
                    value = (keep * value) + (factor * Unsafe.Add(ref source, component));
                }

                ref float pixelAlpha = ref Unsafe.Add(ref pixel, componentCount);
                pixelAlpha = (keep * pixelAlpha) + sourceAlpha;
            }

            pixel = ref Unsafe.Add(ref pixel, pixelStride);
            source = ref Unsafe.Add(ref source, pixelStride);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, groupAlphaStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeGroupGray(in SnapSourceRow row, in ReadOnlySpan<float> groupResults, in Span<float> results, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        ref Vector2 pixel = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector2>(results));
        ref Vector2 source = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector2>(groupResults));
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        bool keepsGroupAlphas = !groupAlphas.IsEmpty;
        int groupAlphaStep = keepsGroupAlphas ? 1 : 0;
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
            if (coverage > 0)
            {
                Vector2 sourceValue = source * row.GetSourceAlpha(coverage, alpha, mask);
                float sourceAlpha = sourceValue.Y;

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                if (keepsGroupAlphas)
                {
                    groupAlpha = SnapCompositing.Union(groupAlpha, sourceAlpha);
                }

                pixel = SnapCompositing.ComposePremultiplied(pixel, sourceValue, sourceAlpha);
            }

            pixel = ref Unsafe.Add(ref pixel, 1);
            source = ref Unsafe.Add(ref source, 1);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, groupAlphaStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeGroupRgb(in SnapSourceRow row, in ReadOnlySpan<float> groupResults, in Span<float> results, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        ref Vector4 pixel = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector4>(results));
        ref Vector4 source = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<float, Vector4>(groupResults));
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        bool keepsGroupAlphas = !groupAlphas.IsEmpty;
        int groupAlphaStep = keepsGroupAlphas ? 1 : 0;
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
            if (coverage > 0)
            {
                Vector4 sourceValue = source * row.GetSourceAlpha(coverage, alpha, mask);
                float sourceAlpha = sourceValue.W;

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                if (keepsGroupAlphas)
                {
                    groupAlpha = SnapCompositing.Union(groupAlpha, sourceAlpha);
                }

                pixel = SnapCompositing.ComposePremultiplied(pixel, sourceValue, sourceAlpha);
            }

            pixel = ref Unsafe.Add(ref pixel, 1);
            source = ref Unsafe.Add(ref source, 1);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, groupAlphaStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ComposeGroupCmyk(in SnapSourceRow row, in ReadOnlySpan<float> groupResults, in Span<float> results, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        ref float pixel = ref MemoryMarshal.GetReference(results);
        ref float source = ref MemoryMarshal.GetReference(groupResults);
        ref float groupShape = ref MemoryMarshal.GetReference(groupShapes);
        bool keepsShape = !groupShapes.IsEmpty;
        int groupShapeStep = keepsShape ? 1 : 0;
        ref float groupAlpha = ref MemoryMarshal.GetReference(groupAlphas);
        bool keepsGroupAlphas = !groupAlphas.IsEmpty;
        int groupAlphaStep = keepsGroupAlphas ? 1 : 0;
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
            if (coverage > 0)
            {
                float factor = row.GetSourceAlpha(coverage, alpha, mask);
                float sourceAlpha = Unsafe.Add(ref source, SnapCompositing.CmykAlphaOffset) * factor;
                ref Vector4 pixelColor = ref Unsafe.As<float, Vector4>(ref pixel);
                ref float pixelAlpha = ref Unsafe.Add(ref pixel, SnapCompositing.CmykAlphaOffset);

                if (keepsShape)
                {
                    groupShape = SnapCompositing.Union(groupShape, row.GetSourceShape(coverage, shape, mask));
                }

                if (keepsGroupAlphas)
                {
                    groupAlpha = SnapCompositing.Union(groupAlpha, sourceAlpha);
                }

                pixelColor = SnapCompositing.ComposePremultiplied(pixelColor, Unsafe.As<float, Vector4>(ref source) * factor, sourceAlpha);
                pixelAlpha = (pixelAlpha * (1 - sourceAlpha)) + sourceAlpha;
            }

            pixel = ref Unsafe.Add(ref pixel, SnapCompositing.CmykPixelStride);
            source = ref Unsafe.Add(ref source, SnapCompositing.CmykPixelStride);
            groupShape = ref Unsafe.Add(ref groupShape, groupShapeStep);
            groupAlpha = ref Unsafe.Add(ref groupAlpha, groupAlphaStep);
            coverage = ref Unsafe.Add(ref coverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, shapeStep);
            alpha = ref Unsafe.Add(ref alpha, alphaStep);
            mask = ref Unsafe.Add(ref mask, maskStep);
        }
    }
}
