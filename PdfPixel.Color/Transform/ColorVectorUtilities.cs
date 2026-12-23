using System;
using System.Numerics;
using System.Runtime.CompilerServices;
#if !NETSTANDARD2_0
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Color.Transform;

/// <summary>
/// Provides utility methods for converting and manipulating color vectors and matrices for color transformations.
/// </summary>
public static class ColorVectorUtilities
{
    private static readonly Vector4 MaxByte = new(255f);
    private static readonly Vector4 ByteOffset = new(0.5f);
    private static readonly Vector4 InverseMaxByte = new(1f / 255f);

    /// <summary>
    /// Converts a 3x3 float matrix to a 4x4 matrix suitable for use with <see cref="Matrix4x4"/>.
    /// </summary>
    /// <param name="matrix3x3">A 3x3 matrix as a two-dimensional float array.</param>
    /// <returns>A 4x4 matrix with the 3x3 values in the upper-left and the rest padded appropriately.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Matrix4x4 ToMatrix4x4(float[,] matrix3x3)
    {
        if (matrix3x3 == null)
        {
            throw new ArgumentNullException(nameof(matrix3x3));
        }

        return new Matrix4x4(
            matrix3x3[0, 0],
            matrix3x3[0, 1],
            matrix3x3[0, 2],
            0,
            matrix3x3[1, 0],
            matrix3x3[1, 1],
            matrix3x3[1, 2],
            0,
            matrix3x3[2, 0],
            matrix3x3[2, 1],
            matrix3x3[2, 2],
            0,
            0,
            0,
            0,
            1);
    }

    /// <summary>
    /// Converts a span of floats to a <see cref="Vector4"/>, padding with 1.0 for missing components.
    /// </summary>
    /// <param name="data">Input span of float values (0-4 elements).</param>
    /// <returns>A <see cref="Vector4"/> with missing elements padded with 1.0.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static Vector4 ToVector4WithOnePadding(in ReadOnlySpan<float> data)
    {
        return data.Length switch
        {
            0 => Vector4.One,
            1 => new Vector4(data[0], 1f, 1f, 1f),
            2 => new Vector4(data[0], data[1], 1f, 1f),
            3 => new Vector4(data[0], data[1], data[2], 1f),
            _ => new Vector4(data[0], data[1], data[2], data[3])
        };
    }

    /// <summary>
    /// Converts a normalized <see cref="Vector4"/> (0-1 range) to a packed RGBA byte structure.
    /// </summary>
    /// <param name="source">Source color vector (0-1 range).</param>
    /// <param name="destination">Destination packed RGBA value (by reference).</param>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void Load01ToRgba(Vector4 source, ref RgbaPacked destination)
    {
        Vector4 scaled = Clamp(source * 255f, Vector4.Zero, MaxByte) + ByteOffset;

        destination.R = (byte)scaled.X;
        destination.G = (byte)scaled.Y;
        destination.B = (byte)scaled.Z;
        destination.A = 255;
    }

    /// <summary>
    /// Converts a normalized <see cref="Vector4"/> (0-1 range) to the color channels of a packed RGBA
    /// value, leaving its alpha channel untouched.
    /// </summary>
    /// <param name="source">Source color vector (0-1 range).</param>
    /// <param name="destination">Destination packed RGBA value (by reference).</param>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void Load01ToRgb(Vector4 source, ref RgbaPacked destination)
    {
        Vector4 scaled = Clamp(source * 255f, Vector4.Zero, MaxByte) + ByteOffset;

        destination.R = (byte)scaled.X;
        destination.G = (byte)scaled.Y;
        destination.B = (byte)scaled.Z;
    }

    /// <summary>
    /// Converts a normalized <see cref="Vector4"/> (0-1 range) to a packed RGB byte structure.
    /// </summary>
    /// <param name="source">Source color vector (0-1 range).</param>
    /// <param name="destination">Destination packed RGB value (by reference).</param>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void Load01ToRgb(Vector4 source, ref RgbPacked destination)
    {
        Vector4 scaled = Clamp(source * 255f, Vector4.Zero, MaxByte) + ByteOffset;

        destination.R = (byte)scaled.X;
        destination.G = (byte)scaled.Y;
        destination.B = (byte)scaled.Z;
    }

    /// <summary>
    /// Converts a packed RGBA value to a normalized <see cref="Vector4"/> (0-1 range), alpha included.
    /// </summary>
    /// <param name="source">Source packed RGBA value.</param>
    /// <returns>A <see cref="Vector4"/> holding the four channels scaled to the 0-1 range.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static Vector4 FromRgbaTo01(this RgbaPacked source)
        => new Vector4(source.R, source.G, source.B, source.A) * InverseMaxByte;

    /// <summary>
    /// Converts a span of floats to a <see cref="Vector4"/>, padding with 0.0 for missing components.
    /// </summary>
    /// <param name="data">Input span of float values (0-4 elements).</param>
    /// <returns>A <see cref="Vector4"/> with missing elements padded with 0.0.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 ToVector4WithZeroPadding(in ReadOnlySpan<float> data)
    {
        return data.Length switch
        {
            0 => Vector4.One,
            1 => new Vector4(data[0], 0, 0, 0),
            2 => new Vector4(data[0], data[1], 0, 0),
            3 => new Vector4(data[0], data[1], data[2], 0),
            _ => new Vector4(data[0], data[1], data[2], data[3])
        };
    }

    /// <summary>
    /// Custom dot product implementation for Vector4 that guarantees
    /// that at least multiplication operation would be vectorized.
    /// </summary>
    /// <param name="a"></param>
    /// <param name="b"></param>
    /// <returns></returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static float CustomDot(Vector4 a, Vector4 b)
    {
        // .NET runtime prefers DPPS instruction for Dot, which is slower than VDPPS by a huge margin.
        // to avoid that, we implement our own version of Dot that uses
        // multiply + manual sum implementation which is surprisingly extremely fast and as fast as VDPPS.
        Vector4 ab = a * b;
        return ab.X + ab.Y + ab.Z + ab.W;
    }

    /// <summary>
    /// Returns the smaller of each pair of components. The result for NaN depends on the platform.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The smaller components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Min(Vector4 left, Vector4 right)
    {
#if NET9_0_OR_GREATER
        return Vector4.MinNative(left, right);
#else
        return Vector4.Min(left, right);
#endif
    }

    /// <summary>
    /// Returns the larger of each pair of components. The result for NaN depends on the platform.
    /// </summary>
    /// <param name="left">The first vector.</param>
    /// <param name="right">The second vector.</param>
    /// <returns>The larger components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Max(Vector4 left, Vector4 right)
    {
#if NET9_0_OR_GREATER
        return Vector4.MaxNative(left, right);
#else
        return Vector4.Max(left, right);
#endif
    }

    /// <summary>
    /// Restricts each component to a range. The result for NaN depends on the platform.
    /// </summary>
    /// <param name="value">The vector to restrict.</param>
    /// <param name="minimum">The smallest value of each component.</param>
    /// <param name="maximum">The largest value of each component.</param>
    /// <returns>The restricted vector.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Clamp(Vector4 value, Vector4 minimum, Vector4 maximum) => Min(Max(value, minimum), maximum);

    /// <summary>
    /// Restricts each element to a range. The result for NaN depends on the platform.
    /// </summary>
    /// <param name="value">The vector to restrict.</param>
    /// <param name="minimum">The smallest value of each element.</param>
    /// <param name="maximum">The largest value of each element.</param>
    /// <returns>The restricted vector.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Clamp(ref readonly Vector<float> value, ref readonly Vector<float> minimum, ref readonly Vector<float> maximum)
    {
#if NET9_0_OR_GREATER
        return Vector.MinNative(Vector.MaxNative(value, minimum), maximum);
#else
        return Vector.Min(Vector.Max(value, minimum), maximum);
#endif
    }

    /// <summary>
    /// Rounds each component toward zero.
    /// </summary>
    /// <param name="value">The vector to round, its components in the range of <see cref="int"/>.</param>
    /// <returns>The whole parts of the components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Truncate(Vector4 value)
    {
#if NET9_0_OR_GREATER
        return Vector128.ConvertToSingle(Vector128.ConvertToInt32Native(value.AsVector128())).AsVector4();
#elif NETSTANDARD2_0
        return new((int)value.X, (int)value.Y, (int)value.Z, (int)value.W);
#else
        return Vector128.ConvertToSingle(Vector128.ConvertToInt32(value.AsVector128())).AsVector4();
#endif
    }

    /// <summary>
    /// Converts a value to an integer, rounded toward zero.
    /// </summary>
    /// <param name="value">The value, in the range of <see cref="int"/>.</param>
    /// <returns>The whole part of the value.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ToInt32(float value)
    {
#if NET9_0_OR_GREATER
        return float.ConvertToIntegerNative<int>(value);
#else
        return (int)value;
#endif
    }

#if !NETSTANDARD2_0
    /// <summary>
    /// Converts each component to an integer, rounded toward zero.
    /// </summary>
    /// <param name="value">The vector to convert, its components in the range of <see cref="int"/>.</param>
    /// <returns>The whole parts of the components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector128<int> ToInt32(Vector4 value)
    {
#if NET9_0_OR_GREATER
        return Vector128.ConvertToInt32Native(value.AsVector128());
#else
        return Vector128.ConvertToInt32(value.AsVector128());
#endif
    }
#endif

    /// <summary>
    /// Converts each element to an integer, rounded toward zero.
    /// </summary>
    /// <param name="value">The vector to convert, its elements in the range of <see cref="int"/>.</param>
    /// <returns>The whole parts of the elements.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<int> ToInt32(ref readonly Vector<float> value)
    {
#if NET9_0_OR_GREATER
        return Vector.ConvertToInt32Native(value);
#else
        return Vector.ConvertToInt32(value);
#endif
    }

    /// <summary>
    /// Selects each component from one of two vectors by whether a value is at most a threshold.
    /// </summary>
    /// <param name="value">The values to compare.</param>
    /// <param name="threshold">The threshold.</param>
    /// <param name="whenTrue">The components where the value is at most the threshold.</param>
    /// <param name="whenFalse">The other components.</param>
    /// <returns>The selected components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 SelectAtMost(Vector4 value, float threshold, Vector4 whenTrue, Vector4 whenFalse)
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
    /// Selects each component from one of two vectors by whether a value is at least a threshold.
    /// </summary>
    /// <param name="value">The values to compare.</param>
    /// <param name="threshold">The threshold.</param>
    /// <param name="whenTrue">The components where the value is at least the threshold.</param>
    /// <param name="whenFalse">The other components.</param>
    /// <returns>The selected components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 SelectAtLeast(Vector4 value, float threshold, Vector4 whenTrue, Vector4 whenFalse)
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

    /// <summary>
    /// Selects each component from one of two vectors by whether a value is at least the threshold of its component.
    /// </summary>
    /// <param name="value">The values to compare.</param>
    /// <param name="threshold">The threshold of each component.</param>
    /// <param name="whenTrue">The components where the value is at least the threshold.</param>
    /// <param name="whenFalse">The other components.</param>
    /// <returns>The selected components.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 SelectAtLeast(Vector4 value, Vector4 threshold, Vector4 whenTrue, Vector4 whenFalse)
    {
#if NETSTANDARD2_0
        return new(
            (value.X >= threshold.X) ? whenTrue.X : whenFalse.X,
            (value.Y >= threshold.Y) ? whenTrue.Y : whenFalse.Y,
            (value.Z >= threshold.Z) ? whenTrue.Z : whenFalse.Z,
            (value.W >= threshold.W) ? whenTrue.W : whenFalse.W);
#else
        Vector128<float> condition = Vector128.GreaterThanOrEqual(value.AsVector128(), threshold.AsVector128());

        return Vector128.ConditionalSelect(condition, whenTrue.AsVector128(), whenFalse.AsVector128()).AsVector4();
#endif
    }

    /// <summary>
    /// Reads consecutive values as a vector, the components they lack set to 1.
    /// </summary>
    /// <param name="values">The first value.</param>
    /// <param name="count">Number of values, 0 to 4.</param>
    /// <returns>The vector.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 LoadWithOnePadding(ref float values, int count)
    {
        switch (count)
        {
            case 0:
            {
                return Vector4.One;
            }
            case 1:
            {
                return new Vector4(values, 1f, 1f, 1f);
            }
            case 2:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), 1f, 1f);
            }
            case 3:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), Unsafe.Add(ref values, 2), 1f);
            }
            default:
            {
                return Unsafe.As<float, Vector4>(ref values);
            }
        }
    }

    /// <summary>
    /// Reads consecutive values as a vector, the components they lack set to 0.
    /// </summary>
    /// <param name="values">The first value.</param>
    /// <param name="count">Number of values, 1 or more; the first four are read.</param>
    /// <returns>The vector.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 LoadWithZeroPadding(ref float values, int count)
    {
        switch (count)
        {
            case 1:
            {
                return new Vector4(values, 0f, 0f, 0f);
            }
            case 2:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), 0f, 0f);
            }
            case 3:
            {
                return new Vector4(values, Unsafe.Add(ref values, 1), Unsafe.Add(ref values, 2), 0f);
            }
            default:
            {
                return Unsafe.As<float, Vector4>(ref values);
            }
        }
    }

    /// <summary>
    /// Writes the first components of a vector to consecutive values.
    /// </summary>
    /// <param name="vector">The vector.</param>
    /// <param name="values">The first value to write.</param>
    /// <param name="count">Number of values, 1 or more; at most four are written.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Store(Vector4 vector, ref float values, int count)
    {
        switch (count)
        {
            case 1:
            {
                values = vector.X;
                break;
            }
            case 2:
            {
                values = vector.X;
                Unsafe.Add(ref values, 1) = vector.Y;
                break;
            }
            case 3:
            {
                values = vector.X;
                Unsafe.Add(ref values, 1) = vector.Y;
                Unsafe.Add(ref values, 2) = vector.Z;
                break;
            }
            default:
            {
                Unsafe.As<float, Vector4>(ref values) = vector;
                break;
            }
        }
    }
}
