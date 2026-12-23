using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Performs color look-up table (CLUT) transformations using multi-dimensional interpolation for ICC color profiles.
/// </summary>
public sealed partial class ClutTransform
{
    /// <summary>
    /// Performs 1D linear interpolation on the CLUT for each color.
    /// </summary>
    /// <param name="colors">The color vectors to replace by the interpolated ones.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Transform1D(in Span<Vector4> colors)
    {
        Vector4 scaleFactors = _scaleFactors;
        Vector4 strideVector = _strideVector;
        int strideX = _strides[0];
        ref Vector4 clut = ref MemoryMarshal.GetReference(_clut.AsSpan());
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            Vector4 scaled = ColorVectorUtilities.Clamp(color * scaleFactors, Vector4.Zero, scaleFactors);
            Vector4 floored = ColorVectorUtilities.Truncate(scaled);
            Vector4 frac = scaled - floored;

            int baseOffset = ColorVectorUtilities.ToInt32(ColorVectorUtilities.CustomDot(floored, strideVector));

            float a = frac.X;
            int sa = (floored.X == scaleFactors.X) ? 0 : strideX;

            float w0 = 1f - a;
            float w1 = a;

            int o0 = baseOffset;
            int o1 = o0 + sa;

            color =
                (Unsafe.Add(ref clut, o0) * w0)
                    + (Unsafe.Add(ref clut, o1) * w1);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// Performs 2D barycentric interpolation on the CLUT for each color.
    /// </summary>
    /// <param name="colors">The color vectors to replace by the interpolated ones.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Transform2D(in Span<Vector4> colors)
    {
        Vector4 scaleFactors = _scaleFactors;
        Vector4 strideVector = _strideVector;
        int strideX = _strides[0];
        int strideY = _strides[1];
        ref Vector4 clut = ref MemoryMarshal.GetReference(_clut.AsSpan());
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            Vector4 scaled = ColorVectorUtilities.Clamp(color * scaleFactors, Vector4.Zero, scaleFactors);
            Vector4 floored = ColorVectorUtilities.Truncate(scaled);
            Vector4 frac = scaled - floored;

            int baseOffset = ColorVectorUtilities.ToInt32(ColorVectorUtilities.CustomDot(floored, strideVector));

            float a = frac.X;
            int sa = (floored.X == scaleFactors.X) ? 0 : strideX;
            float b = frac.Y;
            int sb = (floored.Y == scaleFactors.Y) ? 0 : strideY;

            if (a < b)
            {
                (b, a) = (a, b);
                (sb, sa) = (sa, sb);
            }

            float w0 = 1f - a;
            float w1 = a - b;
            float w2 = b;

            int o0 = baseOffset;
            int o1 = baseOffset + sa;
            int o2 = o1 + sb;

            color =
                (Unsafe.Add(ref clut, o0) * w0)
                    + (Unsafe.Add(ref clut, o1) * w1)
                    + (Unsafe.Add(ref clut, o2) * w2);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// Performs 3D barycentric interpolation on the CLUT for each color.
    /// </summary>
    /// <param name="colors">The color vectors to replace by the interpolated ones.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Transform3D(in Span<Vector4> colors)
    {
        Vector4 scaleFactors = _scaleFactors;
        Vector4 strideVector = _strideVector;
        int strideX = _strides[0];
        int strideY = _strides[1];
        int strideZ = _strides[2];
        ref Vector4 clut = ref MemoryMarshal.GetReference(_clut.AsSpan());
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            Vector4 scaled = ColorVectorUtilities.Clamp(color * scaleFactors, Vector4.Zero, scaleFactors);
            Vector4 floored = ColorVectorUtilities.Truncate(scaled);
            Vector4 frac = scaled - floored;

            int baseOffset = ColorVectorUtilities.ToInt32(ColorVectorUtilities.CustomDot(floored, strideVector));

            float a = frac.X;
            int sa = (floored.X == scaleFactors.X) ? 0 : strideX;
            float b = frac.Y;
            int sb = (floored.Y == scaleFactors.Y) ? 0 : strideY;
            float c = frac.Z;
            int sc = (floored.Z == scaleFactors.Z) ? 0 : strideZ;

            if (a < b)
            {
                (b, a) = (a, b);
                (sb, sa) = (sa, sb);
            }

            if (b < c)
            {
                (c, b) = (b, c);
                (sc, sb) = (sb, sc);
            }

            if (a < b)
            {
                (b, a) = (a, b);
                (sb, sa) = (sa, sb);
            }

            float w0 = 1f - a;
            float w1 = a - b;
            float w2 = b - c;
            float w3 = c;

            int o0 = baseOffset;
            int o1 = baseOffset + sa;
            int o2 = o1 + sb;
            int o3 = o2 + sc;

            color =
                (Unsafe.Add(ref clut, o0) * w0)
                    + (Unsafe.Add(ref clut, o1) * w1)
                    + (Unsafe.Add(ref clut, o2) * w2)
                    + (Unsafe.Add(ref clut, o3) * w3);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// Performs 4D barycentric interpolation on the CLUT for each color.
    /// </summary>
    /// <param name="colors">The color vectors to replace by the interpolated ones.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Transform4D(in Span<Vector4> colors)
    {
        Vector4 scaleFactors = _scaleFactors;
        Vector4 strideVector = _strideVector;
        int strideX = _strides[0];
        int strideY = _strides[1];
        int strideZ = _strides[2];
        int strideW = _strides[3];
        ref Vector4 clut = ref MemoryMarshal.GetReference(_clut.AsSpan());
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            Vector4 scaled = ColorVectorUtilities.Clamp(color * scaleFactors, Vector4.Zero, scaleFactors);
            Vector4 floored = ColorVectorUtilities.Truncate(scaled);
            Vector4 frac = scaled - floored;

            int baseOffset = ColorVectorUtilities.ToInt32(ColorVectorUtilities.CustomDot(floored, strideVector));

            float a = frac.X;
            int sa = (floored.X == scaleFactors.X) ? 0 : strideX;
            float b = frac.Y;
            int sb = (floored.Y == scaleFactors.Y) ? 0 : strideY;
            float c = frac.Z;
            int sc = (floored.Z == scaleFactors.Z) ? 0 : strideZ;
            float d = frac.W;
            int sd = (floored.W == scaleFactors.W) ? 0 : strideW;

            if (a < b)
            {
                (b, a) = (a, b);
                (sb, sa) = (sa, sb);
            }

            if (c < d)
            {
                (d, c) = (c, d);
                (sd, sc) = (sc, sd);
            }

            if (a < c)
            {
                (c, a) = (a, c);
                (sc, sa) = (sa, sc);
            }

            if (b < d)
            {
                (d, b) = (b, d);
                (sd, sb) = (sb, sd);
            }

            if (b < c)
            {
                (c, b) = (b, c);
                (sc, sb) = (sb, sc);
            }

            float w0 = 1f - a;
            float w1 = a - b;
            float w2 = b - c;
            float w3 = c - d;
            float w4 = d;

            int o0 = baseOffset;
            int o1 = baseOffset + sa;
            int o2 = o1 + sb;
            int o3 = o2 + sc;
            int o4 = o3 + sd;

            color =
                (Unsafe.Add(ref clut, o0) * w0)
                    + (Unsafe.Add(ref clut, o1) * w1)
                    + (Unsafe.Add(ref clut, o2) * w2)
                    + (Unsafe.Add(ref clut, o3) * w3)
                    + (Unsafe.Add(ref clut, o4) * w4);
            color = ref Unsafe.Add(ref color, 1);
        }
    }
}
