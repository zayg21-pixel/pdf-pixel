using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if !NETSTANDARD2_0
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The blend functions B(Cb, Cs) of ISO 32000-2 11.3.5; subtractive components are complemented before and after
/// (11.3.4).
/// </summary>
internal static class SnapBlendFunctions
{
    private interface ISeparableBlendFunction
    {
        float Apply(float backdrop, float source);

        Vector4 Apply(Vector4 backdrop, Vector4 source);
    }

    private interface INonSeparableBlendFunction
    {
        void Apply(in ReadOnlySpan<float> backdrop, in ReadOnlySpan<float> source, in Span<float> saturated, in Span<float> result);
    }

    /// <summary>
    /// Returns whether <paramref name="blendMode"/> acts as Normal, B(Cb, Cs) = Cs.
    /// </summary>
    public static bool IsNormal(PdfBlendMode blendMode)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Unknown:
            case PdfBlendMode.Normal:
            case PdfBlendMode.Compatible:
            {
                return true;
            }
            default:
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Writes B(Cb, Cs) to <paramref name="results"/> for every pixel of a row whose shape is above zero; the
    /// <paramref name="componentCount"/> components past those of <paramref name="colorSpace"/> are spot colorants.
    /// </summary>
    public static void BlendRow(
        PdfBlendMode blendMode,
        in ReadOnlySpan<float> backdrops,
        in SnapRowValues sources,
        in SnapRowValues shapes,
        in Span<float> results,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
    {
        SnapBlendingColorModel colorModel = colorSpace.GetBlendingColorModel();
        int processComponentCount = colorSpace.Components;

        if (IsNonSeparable(blendMode))
        {
            BlendNonSeparableRow(blendMode, backdrops, sources.Values, sources.Step, shapes, results, colorModel, componentCount);
        }
        else
        {
            BlendSeparableRow(blendMode, backdrops, sources.Values, sources.Step, shapes, results, componentCount, 0, processComponentCount, colorModel == SnapBlendingColorModel.Cmyk);
        }

        if (componentCount > processComponentCount)
        {
            BlendSeparableRow(
                GetSpotBlendMode(blendMode),
                backdrops,
                sources.Values,
                sources.Step,
                shapes,
                results,
                componentCount,
                processComponentCount,
                componentCount - processComponentCount,
                isSubtractive: true);
        }
    }

    /// <summary>
    /// Returns the blend mode spot colorants blend with: Normal in place of a mode that is not separable and
    /// white-preserving (ISO 32000-2 11.7.4.2).
    /// </summary>
    private static PdfBlendMode GetSpotBlendMode(PdfBlendMode blendMode)
    {
        if (IsNonSeparable(blendMode) || blendMode == PdfBlendMode.Difference || blendMode == PdfBlendMode.Exclusion)
        {
            return PdfBlendMode.Normal;
        }
        else
        {
            return blendMode;
        }
    }

    private static bool IsNonSeparable(PdfBlendMode blendMode)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Hue:
            case PdfBlendMode.Saturation:
            case PdfBlendMode.Color:
            case PdfBlendMode.Luminosity:
            {
                return true;
            }
            default:
            {
                return false;
            }
        }
    }

    private static void BlendSeparableRow(
        PdfBlendMode blendMode,
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        int pixelComponentCount,
        int firstComponent,
        int componentCount,
        bool isSubtractive)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Multiply:
            {
                BlendSeparableRow<MultiplyFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Screen:
            {
                BlendSeparableRow<ScreenFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Overlay:
            {
                BlendSeparableRow<OverlayFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Darken:
            {
                BlendSeparableRow<DarkenFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Lighten:
            {
                BlendSeparableRow<LightenFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.ColorDodge:
            {
                BlendSeparableRow<ColorDodgeFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.ColorBurn:
            {
                BlendSeparableRow<ColorBurnFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.HardLight:
            {
                BlendSeparableRow<HardLightFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.SoftLight:
            {
                BlendSeparableRow<SoftLightFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Difference:
            {
                BlendSeparableRow<DifferenceFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case PdfBlendMode.Exclusion:
            {
                BlendSeparableRow<ExclusionFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            default:
            {
                BlendSeparableRow<SourceFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
        }
    }

    private static void BlendSeparableRow<TFunction>(
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        int pixelComponentCount,
        int firstComponent,
        int componentCount,
        bool isSubtractive)
        where TFunction : struct, ISeparableBlendFunction
    {
        switch (componentCount)
        {
            case 1:
            {
                BlendSeparableRow<TFunction, SnapOneComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, isSubtractive);
                break;
            }
            case 3:
            {
                BlendSeparableRow<TFunction, SnapThreeComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, isSubtractive);
                break;
            }
            case 4:
            {
                BlendSeparableRow<TFunction, SnapFourComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, isSubtractive);
                break;
            }
            default:
            {
                BlendSeparableRowComponents<TFunction>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void BlendSeparableRow<TFunction, TLayout>(
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        int pixelComponentCount,
        int firstComponent,
        bool isSubtractive)
        where TFunction : struct, ISeparableBlendFunction
        where TLayout : struct, ISnapComponentLayout
    {
        TFunction function = default;
        TLayout layout = default;
        Vector4 complement = new(isSubtractive ? 1f : 0f);
        float sign = isSubtractive ? -1f : 1f;
        int count = results.Length / pixelComponentCount;
        int sourceComponentStep = sourceStep * pixelComponentCount;
        int shapeStep = shapes.Step;
        ref float backdrop = ref Unsafe.Add(ref MemoryMarshal.GetReference(backdrops), firstComponent);
        ref float source = ref Unsafe.Add(ref MemoryMarshal.GetReference(sources), firstComponent);
        ref float result = ref Unsafe.Add(ref MemoryMarshal.GetReference(results), firstComponent);
        ref float shape = ref MemoryMarshal.GetReference(shapes.Values);

        for (int index = 0; index < count; index++)
        {
            if (shape > 0)
            {
                // An additive value is the value itself, a subtractive one its complement: complement + sign·value.
                Vector4 backdropValue = complement + (layout.LoadColor(ref backdrop) * sign);
                Vector4 sourceValue = complement + (layout.LoadColor(ref source) * sign);

                layout.StoreColor(ref result, complement + (function.Apply(backdropValue, sourceValue) * sign));
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelComponentCount);
            source = ref Unsafe.Add(ref source, sourceComponentStep);
            result = ref Unsafe.Add(ref result, pixelComponentCount);
            shape = ref Unsafe.Add(ref shape, shapeStep);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void BlendSeparableRowComponents<TFunction>(
        in ReadOnlySpan<float> backdrops,
        in ReadOnlySpan<float> sources,
        int sourceStep,
        in SnapRowValues shapes,
        in Span<float> results,
        int pixelComponentCount,
        int firstComponent,
        int componentCount,
        bool isSubtractive)
        where TFunction : struct, ISeparableBlendFunction
    {
        TFunction function = default;
        float complement = isSubtractive ? 1f : 0f;
        float sign = isSubtractive ? -1f : 1f;
        int count = results.Length / pixelComponentCount;
        int sourceComponentStep = sourceStep * pixelComponentCount;
        int shapeStep = shapes.Step;
        ref float backdrop = ref Unsafe.Add(ref MemoryMarshal.GetReference(backdrops), firstComponent);
        ref float source = ref Unsafe.Add(ref MemoryMarshal.GetReference(sources), firstComponent);
        ref float result = ref Unsafe.Add(ref MemoryMarshal.GetReference(results), firstComponent);
        ref float shape = ref MemoryMarshal.GetReference(shapes.Values);

        for (int index = 0; index < count; index++)
        {
            if (shape > 0)
            {
                // An additive value is the value itself, a subtractive one its complement: complement + sign·value.
                for (int component = 0; component < componentCount; component++)
                {
                    float backdropValue = complement + (sign * Unsafe.Add(ref backdrop, component));
                    float sourceValue = complement + (sign * Unsafe.Add(ref source, component));
                    Unsafe.Add(ref result, component) = complement + (sign * function.Apply(backdropValue, sourceValue));
                }
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelComponentCount);
            source = ref Unsafe.Add(ref source, sourceComponentStep);
            result = ref Unsafe.Add(ref result, pixelComponentCount);
            shape = ref Unsafe.Add(ref shape, shapeStep);
        }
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

    private static float Screen(float backdrop, float source) => backdrop + source - (backdrop * source);

    private static float HardLight(float backdrop, float source)
    {
        if (source <= 0.5f)
        {
            return backdrop * 2 * source;
        }

        return Screen(backdrop, (2 * source) - 1);
    }

    private static float SoftLight(float backdrop, float source)
    {
        if (source <= 0.5f)
        {
            return backdrop - ((1 - (2 * source)) * backdrop * (1 - backdrop));
        }

        float darkened = (backdrop <= 0.25f)
            ? ((((16 * backdrop) - 12) * backdrop) + 4) * backdrop
            : (float)Math.Sqrt(backdrop);

        return backdrop + (((2 * source) - 1) * (darkened - backdrop));
    }

    private static Vector4 Screen(Vector4 backdrop, Vector4 source) => backdrop + source - (backdrop * source);

    private static Vector4 HardLight(Vector4 backdrop, Vector4 source)
    {
        Vector4 doubledSource = source * 2;

        return SelectAtMost(source, 0.5f, backdrop * doubledSource, Screen(backdrop, doubledSource - Vector4.One));
    }

    private static Vector4 SoftLight(Vector4 backdrop, Vector4 source)
    {
        Vector4 doubledSource = source * 2;
        Vector4 lightened = backdrop - ((Vector4.One - doubledSource) * backdrop * (Vector4.One - backdrop));
        Vector4 darkened = SelectAtMost(backdrop, 0.25f, ((((backdrop * 16) - new Vector4(12)) * backdrop) + new Vector4(4)) * backdrop, Vector4.SquareRoot(backdrop));
        Vector4 darkenedResult = backdrop + ((doubledSource - Vector4.One) * (darkened - backdrop));

        return SelectAtMost(source, 0.5f, lightened, darkenedResult);
    }

    /// <summary>
    /// Returns the lanes of <paramref name="whenTrue"/> where <paramref name="value"/> is at most
    /// <paramref name="threshold"/>, those of <paramref name="whenFalse"/> elsewhere.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 SelectAtMost(Vector4 value, float threshold, Vector4 whenTrue, Vector4 whenFalse)
    {
#if NETSTANDARD2_0
        return new(
            (value.X <= threshold) ? whenTrue.X : whenFalse.X,
            (value.Y <= threshold) ? whenTrue.Y : whenFalse.Y,
            (value.Z <= threshold) ? whenTrue.Z : whenFalse.Z,
            (value.W <= threshold) ? whenTrue.W : whenFalse.W);
#else
        Vector128<float> condition = Vector128.LessThanOrEqual(value.AsVector128(), Vector128.Create(threshold));

        return Vector128.ConditionalSelect(condition, whenTrue.AsVector128(), whenFalse.AsVector128()).AsVector4();
#endif
    }

    /// <summary>
    /// Returns the lanes of <paramref name="whenTrue"/> where <paramref name="value"/> is at least
    /// <paramref name="threshold"/>, those of <paramref name="whenFalse"/> elsewhere.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 SelectAtLeast(Vector4 value, float threshold, Vector4 whenTrue, Vector4 whenFalse)
    {
#if NETSTANDARD2_0
        return new(
            (value.X >= threshold) ? whenTrue.X : whenFalse.X,
            (value.Y >= threshold) ? whenTrue.Y : whenFalse.Y,
            (value.Z >= threshold) ? whenTrue.Z : whenFalse.Z,
            (value.W >= threshold) ? whenTrue.W : whenFalse.W);
#else
        Vector128<float> condition = Vector128.GreaterThanOrEqual(value.AsVector128(), Vector128.Create(threshold));

        return Vector128.ConditionalSelect(condition, whenTrue.AsVector128(), whenFalse.AsVector128()).AsVector4();
#endif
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

    private readonly struct SourceFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => source;

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => source;
    }

    private readonly struct MultiplyFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => backdrop * source;

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => backdrop * source;
    }

    private readonly struct ScreenFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => Screen(backdrop, source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Screen(backdrop, source);
    }

    private readonly struct OverlayFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => HardLight(source, backdrop);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => HardLight(source, backdrop);
    }

    private readonly struct DarkenFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => Math.Min(backdrop, source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Min(backdrop, source);
    }

    private readonly struct LightenFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => Math.Max(backdrop, source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Max(backdrop, source);
    }

    private readonly struct ColorDodgeFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source)
        {
            if (backdrop <= 0)
            {
                return 0;
            }

            return (source >= 1) ? 1 : Math.Min(1, backdrop / (1 - source));
        }

        public Vector4 Apply(Vector4 backdrop, Vector4 source)
        {
            Vector4 dodged = Vector4.Min(Vector4.One, backdrop / (Vector4.One - source));
            Vector4 saturated = SelectAtLeast(source, 1, Vector4.One, dodged);

            return SelectAtMost(backdrop, 0, Vector4.Zero, saturated);
        }
    }

    private readonly struct ColorBurnFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source)
        {
            if (backdrop >= 1)
            {
                return 1;
            }

            return (source <= 0) ? 0 : 1 - Math.Min(1, (1 - backdrop) / source);
        }

        public Vector4 Apply(Vector4 backdrop, Vector4 source)
        {
            Vector4 burned = Vector4.One - Vector4.Min(Vector4.One, (Vector4.One - backdrop) / source);
            Vector4 cleared = SelectAtMost(source, 0, Vector4.Zero, burned);

            return SelectAtLeast(backdrop, 1, Vector4.One, cleared);
        }
    }

    private readonly struct HardLightFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => HardLight(backdrop, source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => HardLight(backdrop, source);
    }

    private readonly struct SoftLightFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => SoftLight(backdrop, source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => SoftLight(backdrop, source);
    }

    private readonly struct DifferenceFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => Math.Abs(backdrop - source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Abs(backdrop - source);
    }

    private readonly struct ExclusionFunction : ISeparableBlendFunction
    {
        public float Apply(float backdrop, float source) => backdrop + source - (2 * backdrop * source);

        public Vector4 Apply(Vector4 backdrop, Vector4 source) => backdrop + source - (backdrop * 2 * source);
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
