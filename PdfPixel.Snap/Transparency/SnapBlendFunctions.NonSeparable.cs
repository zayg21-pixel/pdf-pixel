using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The non-separable blend functions (ISO 32000-2 11.3.5.3), on the color as a whole.
/// </summary>
internal static partial class SnapBlendFunctions
{
    private interface INonSeparableBlendFunction
    {
        void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result);
    }

    private static void BlendNonSeparableRow(
        PdfBlendMode blendMode,
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        SnapBlendingColorModel colorModel,
        int pixelComponentCount)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Hue:
            {
                BlendNonSeparableRow<HueFunction>(backdrops, sources, sourceStep, shapes, results, colorModel, pixelComponentCount, useSourceBlack: false);
                break;
            }
            case PdfBlendMode.Saturation:
            {
                BlendNonSeparableRow<SaturationFunction>(backdrops, sources, sourceStep, shapes, results, colorModel, pixelComponentCount, useSourceBlack: false);
                break;
            }
            case PdfBlendMode.Color:
            {
                BlendNonSeparableRow<ColorFunction>(backdrops, sources, sourceStep, shapes, results, colorModel, pixelComponentCount, useSourceBlack: false);
                break;
            }
            default:
            {
                BlendNonSeparableRow<LuminosityFunction>(backdrops, sources, sourceStep, shapes, results, colorModel, pixelComponentCount, useSourceBlack: true);
                break;
            }
        }
    }

    /// <summary>
    /// Applies a non-separable blend function by the RGB formulas of 11.3.5.3: gray blends as equal RGB and returns by
    /// luminosity; CMYK blends complemented CMY as RGB and takes K from the backdrop, or the source when
    /// <paramref name="useSourceBlack"/> is set.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void BlendNonSeparableRow<TFunction>(
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        SnapBlendingColorModel colorModel,
        int pixelComponentCount,
        bool useSourceBlack)
        where TFunction : struct, INonSeparableBlendFunction
    {
        TFunction function = default;
        Span<float> backdrop = stackalloc float[3];
        Span<float> source = stackalloc float[3];
        Span<float> saturated = stackalloc float[3];
        Span<float> blended = stackalloc float[3];
        int componentCount = GetComponentCount(colorModel);
        int count = results.Length / pixelComponentCount;
        int sourceComponentStep = sourceStep * pixelComponentCount;
        int shapeStep = shapes.Step;
        ref float shape = ref MemoryMarshal.GetReference(shapes.Values);
        int offset = 0;
        int sourceOffset = 0;

        for (int index = 0; index < count; index++)
        {
            if (shape > 0)
            {
                ReadOnlySpan<float> backdropColor = backdrops.Slice(offset, componentCount);
                ReadOnlySpan<float> sourceColor = sources.Slice(sourceOffset, componentCount);
                Span<float> result = results.Slice(offset, componentCount);

                if (colorModel == SnapBlendingColorModel.Rgb)
                {
                    function.Apply(backdropColor, sourceColor, saturated, result);
                }
                else
                {
                    LoadRgb(backdropColor, colorModel, backdrop);
                    LoadRgb(sourceColor, colorModel, source);
                    function.Apply(backdrop, source, saturated, blended);
                    StoreRgb(blended, colorModel, result);
                }

                if (colorModel == SnapBlendingColorModel.Cmyk)
                {
                    result[3] = useSourceBlack ? sourceColor[3] : backdropColor[3];
                }
            }

            offset += pixelComponentCount;
            sourceOffset += sourceComponentStep;
            shape = ref Unsafe.Add(ref shape, shapeStep);
        }
    }

    private static int GetComponentCount(SnapBlendingColorModel colorModel)
    {
        switch (colorModel)
        {
            case SnapBlendingColorModel.Gray:
            {
                return 1;
            }
            case SnapBlendingColorModel.Rgb:
            {
                return 3;
            }
            default:
            {
                return 4;
            }
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void LoadRgb(in ReadOnlySpan<float> color, SnapBlendingColorModel colorModel, in Span<float> rgb)
    {
        if (colorModel == SnapBlendingColorModel.Gray)
        {
            rgb.Fill(color[0]);
        }
        else
        {
            for (int component = 0; component < 3; component++)
            {
                rgb[component] = 1 - color[component];
            }
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void StoreRgb(in ReadOnlySpan<float> rgb, SnapBlendingColorModel colorModel, in Span<float> color)
    {
        if (colorModel == SnapBlendingColorModel.Gray)
        {
            color[0] = GetLuminosity(rgb);
        }
        else
        {
            for (int component = 0; component < 3; component++)
            {
                color[component] = 1 - rgb[component];
            }
        }
    }

    private static float GetLuminosity(in ReadOnlySpan<float> color) => (0.3f * color[0]) + (0.59f * color[1]) + (0.11f * color[2]);

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void SetLuminosity(in ReadOnlySpan<float> color, float luminosity, in Span<float> result)
    {
        float delta = luminosity - GetLuminosity(color);

        for (int component = 0; component < 3; component++)
        {
            result[component] = color[component] + delta;
        }

        ClipColor(result);
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ClipColor(in Span<float> color)
    {
        float luminosity = GetLuminosity(color);
        float minimum = Math.Min(color[0], Math.Min(color[1], color[2]));
        float maximum = Math.Max(color[0], Math.Max(color[1], color[2]));

        for (int component = 0; component < 3; component++)
        {
            if (minimum < 0)
            {
                color[component] = luminosity + ((color[component] - luminosity) * luminosity / (luminosity - minimum));
            }

            if (maximum > 1)
            {
                color[component] = luminosity + ((color[component] - luminosity) * (1 - luminosity) / (maximum - luminosity));
            }
        }
    }

    private static float GetSaturation(in ReadOnlySpan<float> color)
        => Math.Max(color[0], Math.Max(color[1], color[2])) - Math.Min(color[0], Math.Min(color[1], color[2]));

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void SetSaturation(in ReadOnlySpan<float> color, float saturation, in Span<float> result)
    {
        float minimum = Math.Min(color[0], Math.Min(color[1], color[2]));
        float maximum = Math.Max(color[0], Math.Max(color[1], color[2]));
        float range = maximum - minimum;

        for (int component = 0; component < 3; component++)
        {
            // The spec's Cmid formula, applied to every component: the maximum lands on s, the minimum on 0.
            result[component] = (range > 0) ? (color[component] - minimum) * (saturation / range) : 0;
        }
    }

    private readonly struct HueFunction : INonSeparableBlendFunction
    {
        public void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result)
        {
            SetSaturation(source, GetSaturation(backdrop), saturated);
            SetLuminosity(saturated, GetLuminosity(backdrop), result);
        }
    }

    private readonly struct SaturationFunction : INonSeparableBlendFunction
    {
        public void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result)
        {
            SetSaturation(backdrop, GetSaturation(source), saturated);
            SetLuminosity(saturated, GetLuminosity(backdrop), result);
        }
    }

    private readonly struct ColorFunction : INonSeparableBlendFunction
    {
        public void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result)
            => SetLuminosity(source, GetLuminosity(backdrop), result);
    }

    private readonly struct LuminosityFunction : INonSeparableBlendFunction
    {
        public void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result)
            => SetLuminosity(backdrop, GetLuminosity(source), result);
    }
}
