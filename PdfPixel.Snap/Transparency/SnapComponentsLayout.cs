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

        return LoadLanes(ref Unsafe.Add(ref values, first), componentCount - first);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void StoreColor(ref float values, int componentCount, int chunk, Vector4 color)
    {
        int first = chunk * 4;

        StoreLanes(ref Unsafe.Add(ref values, first), componentCount - first, color);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk)
    {
        int first = chunk * 4;

        // The pixel's alpha follows its components, so one lane more may be read as a whole vector.
        return LoadLanes(ref Unsafe.Add(ref pixel, first), componentCount + 1 - first);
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

    /// <summary>
    /// Returns the first <paramref name="laneCount"/> values at <paramref name="values"/>, at most four, the other lanes
    /// zero.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 LoadLanes(ref float values, int laneCount)
    {
        switch (laneCount)
        {
            case 1:
            {
                return new Vector4(values, 0, 0, 0);
            }
            case 2:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), 0, 0);
            }
            case 3:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), Unsafe.Add(ref values, 2), 0);
            }
            default:
            {
                return Unsafe.As<float, Vector4>(ref values);
            }
        }
    }

    /// <summary>
    /// Writes the first <paramref name="laneCount"/> lanes of <paramref name="color"/>, at most four, to
    /// <paramref name="values"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void StoreLanes(ref float values, int laneCount, Vector4 color)
    {
        switch (laneCount)
        {
            case 1:
            {
                values = color.X;
                break;
            }
            case 2:
            {
                values = color.X;
                Unsafe.Add(ref values, 1) = color.Y;
                break;
            }
            case 3:
            {
                values = color.X;
                Unsafe.Add(ref values, 1) = color.Y;
                Unsafe.Add(ref values, 2) = color.Z;
                break;
            }
            default:
            {
                Unsafe.As<float, Vector4>(ref values) = color;
                break;
            }
        }
    }
}
