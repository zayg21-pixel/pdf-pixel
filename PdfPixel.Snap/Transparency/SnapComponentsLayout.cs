using PdfPixel.Color.Transform;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Any number of color components, four per chunk, the last chunk in its first lanes; a pixel's alpha follows them.
/// </summary>
internal readonly struct SnapComponentsLayout : ISnapComponentLayout
{
    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetChunkCount(int componentCount) => (componentCount + 3) / 4;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadColor(ref float values, int componentCount, int chunk)
    {
        int first = chunk * 4;

        return ColorVectorUtilities.LoadWithZeroPadding(ref Unsafe.Add(ref values, first), componentCount - first);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StoreColor(ref float values, int componentCount, int chunk, Vector4 color)
    {
        int first = chunk * 4;

        ColorVectorUtilities.Store(color, ref Unsafe.Add(ref values, first), componentCount - first);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk)
    {
        int first = chunk * 4;

        // The pixel's alpha follows its components, so one lane more may be read as a whole vector.
        return ColorVectorUtilities.LoadWithZeroPadding(ref Unsafe.Add(ref pixel, first), componentCount + 1 - first);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StorePixel(ref float pixel, int componentCount, int chunk, Vector4 color, float alpha)
    {
        StoreColor(ref pixel, componentCount, chunk, color);

        if (chunk == GetChunkCount(componentCount) - 1)
        {
            Unsafe.Add(ref pixel, componentCount) = alpha;
        }
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposeOpaque(ref float pixel, ref float color, int componentCount, float sourceAlpha)
    {
        float alpha = (Unsafe.Add(ref pixel, componentCount) * (1 - sourceAlpha)) + sourceAlpha;
        int chunkCount = GetChunkCount(componentCount);

        for (int chunk = 0; chunk < chunkCount; chunk++)
        {
            Vector4 composed = SnapCompositing.ComposeOpaque(LoadPixelColor(ref pixel, componentCount, chunk), LoadColor(ref color, componentCount, chunk), sourceAlpha);

            StorePixel(ref pixel, componentCount, chunk, composed, alpha);
        }
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ComposePremultiplied(ref float pixel, ref float source, int componentCount, float factor, float sourceAlpha)
    {
        float alpha = (Unsafe.Add(ref pixel, componentCount) * (1 - sourceAlpha)) + sourceAlpha;
        int chunkCount = GetChunkCount(componentCount);

        for (int chunk = 0; chunk < chunkCount; chunk++)
        {
            Vector4 sourceValue = LoadPixelColor(ref source, componentCount, chunk) * factor;

            StorePixel(ref pixel, componentCount, chunk, SnapCompositing.ComposePremultiplied(LoadPixelColor(ref pixel, componentCount, chunk), sourceValue, sourceAlpha), alpha);
        }
    }
}
