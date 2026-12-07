using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The per-pixel terms the compositing formulas of ISO 32000-2 11.3 and 11.4 share, on premultiplied color (P = α·C).
/// </summary>
internal static class SnapCompositing
{
    /// <summary>
    /// The number of components of an RGB color.
    /// </summary>
    public const int RgbComponentCount = 3;

    /// <summary>
    /// The number of components of a CMYK color.
    /// </summary>
    public const int CmykComponentCount = 4;

    /// <summary>
    /// The number of values of a CMYK pixel: its components, then alpha.
    /// </summary>
    public const int CmykPixelStride = 5;

    /// <summary>
    /// The offset of alpha in a CMYK pixel.
    /// </summary>
    public const int CmykAlphaOffset = 4;

    /// <summary>
    /// Returns P′ = (1 − αs)·P + Cs for a premultiplied source.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 ComposePremultiplied(Vector2 pixel, Vector2 sourceValue, float sourceAlpha)
    {
        if (sourceAlpha >= 1)
        {
            return sourceValue;
        }
        else if (sourceAlpha <= 0)
        {
            return pixel;
        }
        else
        {
#if NET9_0_OR_GREATER
            return Vector2.FusedMultiplyAdd(pixel, new Vector2(1 - sourceAlpha), sourceValue);
#else
            return (pixel * (1 - sourceAlpha)) + sourceValue;
#endif
        }
    }

    /// <summary>
    /// Returns P′ = (1 − αs)·P + Cs for a premultiplied source.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 ComposePremultiplied(Vector4 pixel, Vector4 sourceValue, float sourceAlpha)
    {
        if (sourceAlpha >= 1)
        {
            return sourceValue;
        }
        else if (sourceAlpha <= 0)
        {
            return pixel;
        }
        else
        {
#if NET9_0_OR_GREATER
            return Vector4.FusedMultiplyAdd(pixel, new Vector4(1 - sourceAlpha), sourceValue);
#else
            return (pixel * (1 - sourceAlpha)) + sourceValue;
#endif
        }
    }

    /// <summary>
    /// Returns P′ = (1 − αs)·P + αs·Cs for a source of opaque color.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 ComposeOpaque(Vector2 pixel, Vector2 source, float sourceAlpha)
    {
        if (sourceAlpha >= 1)
        {
            return source;
        }
        else if (sourceAlpha <= 0)
        {
            return pixel;
        }
        else
        {
            return Vector2.Lerp(pixel, source, sourceAlpha);
        }
    }

    /// <summary>
    /// Returns P′ = (1 − αs)·P + αs·Cs for a source of opaque color.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 ComposeOpaque(Vector4 pixel, Vector4 source, float sourceAlpha)
    {
        if (sourceAlpha >= 1)
        {
            return source;
        }
        else if (sourceAlpha <= 0)
        {
            return pixel;
        }
        else
        {
            return Vector4.Lerp(pixel, source, sourceAlpha);
        }
    }

    /// <summary>
    /// Returns the union of two shapes or alphas: b ∪ s = b + s − b·s.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Union(float backdrop, float source) => backdrop + source - (backdrop * source);
}
