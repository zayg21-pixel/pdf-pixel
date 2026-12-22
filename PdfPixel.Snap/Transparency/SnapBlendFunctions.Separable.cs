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
/// The separable blend functions (ISO 32000-2 11.3.5.2), applied to every component alike.
/// </summary>
internal static partial class SnapBlendFunctions
{
    private interface ISeparableBlendFunction
    {
        Vector4 Apply(Vector4 backdrop, Vector4 source);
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
                BlendSeparableRow<TFunction, SnapOneComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case 3:
            {
                BlendSeparableRow<TFunction, SnapThreeComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            case 4:
            {
                BlendSeparableRow<TFunction, SnapFourComponentLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
                break;
            }
            default:
            {
                BlendSeparableRow<TFunction, SnapComponentsLayout>(backdrops, sources, sourceStep, shapes, results, pixelComponentCount, firstComponent, componentCount, isSubtractive);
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
        int componentCount,
        bool isSubtractive)
        where TFunction : struct, ISeparableBlendFunction
        where TLayout : struct, ISnapComponentLayout
    {
        TFunction function = default;
        TLayout layout = default;
        int chunkCount = layout.GetChunkCount(componentCount);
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
                for (int chunk = 0; chunk < chunkCount; chunk++)
                {
                    Vector4 backdropValue = complement + (layout.LoadColor(ref backdrop, componentCount, chunk) * sign);
                    Vector4 sourceValue = complement + (layout.LoadColor(ref source, componentCount, chunk) * sign);

                    layout.StoreColor(ref result, componentCount, chunk, complement + (function.Apply(backdropValue, sourceValue) * sign));
                }
            }

            backdrop = ref Unsafe.Add(ref backdrop, pixelComponentCount);
            source = ref Unsafe.Add(ref source, sourceComponentStep);
            result = ref Unsafe.Add(ref result, pixelComponentCount);
            shape = ref Unsafe.Add(ref shape, shapeStep);
        }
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

    private readonly struct SourceFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => source;
    }

    private readonly struct MultiplyFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => backdrop * source;
    }

    private readonly struct ScreenFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Screen(backdrop, source);
    }

    private readonly struct OverlayFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => HardLight(source, backdrop);
    }

    private readonly struct DarkenFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Min(backdrop, source);
    }

    private readonly struct LightenFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Max(backdrop, source);
    }

    private readonly struct ColorDodgeFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source)
        {
            Vector4 dodged = Vector4.Min(Vector4.One, backdrop / (Vector4.One - source));
            Vector4 saturated = SelectAtLeast(source, 1, Vector4.One, dodged);

            return SelectAtMost(backdrop, 0, Vector4.Zero, saturated);
        }
    }

    private readonly struct ColorBurnFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source)
        {
            Vector4 burned = Vector4.One - Vector4.Min(Vector4.One, (Vector4.One - backdrop) / source);
            Vector4 cleared = SelectAtMost(source, 0, Vector4.Zero, burned);

            return SelectAtLeast(backdrop, 1, Vector4.One, cleared);
        }
    }

    private readonly struct HardLightFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => HardLight(backdrop, source);
    }

    private readonly struct SoftLightFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => SoftLight(backdrop, source);
    }

    private readonly struct DifferenceFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => Vector4.Abs(backdrop - source);
    }

    private readonly struct ExclusionFunction : ISeparableBlendFunction
    {
        public Vector4 Apply(Vector4 backdrop, Vector4 source) => backdrop + source - (backdrop * 2 * source);
    }
}
