using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Three color components, in the first three lanes; a pixel with its alpha fills all four.
/// </summary>
internal readonly struct SnapThreeComponentLayout : ISnapComponentLayout
{
    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetChunkCount(int componentCount) => 1;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadColor(ref float values, int componentCount, int chunk)
        => new(values, Unsafe.Add(ref values, 1), Unsafe.Add(ref values, 2), 0);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StoreColor(ref float values, int componentCount, int chunk, Vector4 color)
    {
        values = color.X;
        Unsafe.Add(ref values, 1) = color.Y;
        Unsafe.Add(ref values, 2) = color.Z;
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk) => Unsafe.As<float, Vector4>(ref pixel);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StorePixel(ref float pixel, int componentCount, int chunk, Vector4 color, float alpha)
        => Unsafe.As<float, Vector4>(ref pixel) = new Vector4(color.X, color.Y, color.Z, alpha);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposeOpaque(ref float pixel, ref float color, int componentCount, float sourceAlpha)
    {
        ref Vector4 pixelValue = ref Unsafe.As<float, Vector4>(ref pixel);
        pixelValue = SnapCompositing.ComposeOpaque(pixelValue, new Vector4(color, Unsafe.Add(ref color, 1), Unsafe.Add(ref color, 2), 1f), sourceAlpha);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposePremultiplied(ref float pixel, ref float source, int componentCount, float factor, float sourceAlpha)
    {
        ref Vector4 pixelValue = ref Unsafe.As<float, Vector4>(ref pixel);
        pixelValue = SnapCompositing.ComposePremultiplied(pixelValue, Unsafe.As<float, Vector4>(ref source) * factor, sourceAlpha);
    }
}
