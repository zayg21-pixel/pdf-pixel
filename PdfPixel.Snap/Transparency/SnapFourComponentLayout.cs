using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Four color components, in all four lanes; a pixel's alpha follows them.
/// </summary>
internal readonly struct SnapFourComponentLayout : ISnapComponentLayout
{
    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetChunkCount(int componentCount) => 1;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadColor(ref float values, int componentCount, int chunk) => Unsafe.As<float, Vector4>(ref values);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StoreColor(ref float values, int componentCount, int chunk, Vector4 color) => Unsafe.As<float, Vector4>(ref values) = color;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk) => Unsafe.As<float, Vector4>(ref pixel);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StorePixel(ref float pixel, int componentCount, int chunk, Vector4 color, float alpha)
    {
        Unsafe.As<float, Vector4>(ref pixel) = color;
        Unsafe.Add(ref pixel, 4) = alpha;
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposeOpaque(ref float pixel, ref float color, int componentCount, float sourceAlpha)
    {
        ref Vector4 pixelColor = ref Unsafe.As<float, Vector4>(ref pixel);
        ref float pixelAlpha = ref Unsafe.Add(ref pixel, 4);
        pixelColor = SnapCompositing.ComposeOpaque(pixelColor, Unsafe.As<float, Vector4>(ref color), sourceAlpha);
        pixelAlpha = (pixelAlpha * (1 - sourceAlpha)) + sourceAlpha;
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposePremultiplied(ref float pixel, ref float source, int componentCount, float factor, float sourceAlpha)
    {
        ref Vector4 pixelColor = ref Unsafe.As<float, Vector4>(ref pixel);
        ref float pixelAlpha = ref Unsafe.Add(ref pixel, 4);
        pixelColor = SnapCompositing.ComposePremultiplied(pixelColor, Unsafe.As<float, Vector4>(ref source) * factor, sourceAlpha);
        pixelAlpha = (pixelAlpha * (1 - sourceAlpha)) + sourceAlpha;
    }
}
