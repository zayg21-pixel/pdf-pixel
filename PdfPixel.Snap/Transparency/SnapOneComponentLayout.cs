using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// One color component, in the first lane.
/// </summary>
internal readonly struct SnapOneComponentLayout : ISnapComponentLayout
{
    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetChunkCount(int componentCount) => 1;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadColor(ref float values, int componentCount, int chunk) => new(values, 0, 0, 0);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StoreColor(ref float values, int componentCount, int chunk, Vector4 color) => values = color.X;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk) => new(pixel, 0, 0, 0);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StorePixel(ref float pixel, int componentCount, int chunk, Vector4 color, float alpha)
        => Unsafe.As<float, Vector2>(ref pixel) = new Vector2(color.X, alpha);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposeOpaque(ref float pixel, ref float color, int componentCount, float sourceAlpha)
    {
        ref Vector2 pixelValue = ref Unsafe.As<float, Vector2>(ref pixel);
        pixelValue = SnapCompositing.ComposeOpaque(pixelValue, new Vector2(color, 1f), sourceAlpha);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposePremultiplied(ref float pixel, ref float source, int componentCount, float factor, float sourceAlpha)
    {
        ref Vector2 pixelValue = ref Unsafe.As<float, Vector2>(ref pixel);
        pixelValue = SnapCompositing.ComposePremultiplied(pixelValue, Unsafe.As<float, Vector2>(ref source) * factor, sourceAlpha);
    }
}
