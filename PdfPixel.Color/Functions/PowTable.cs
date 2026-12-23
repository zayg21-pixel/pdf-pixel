using System;
using System.Numerics;
using System.Runtime.CompilerServices;
#if !NETSTANDARD2_0
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Color.Functions;

/// <summary>
/// Creates tables of x^alpha and evaluates x^alpha with them: a piecewise linear approximation for finite floats,
/// using exponent/mantissa split.
/// For negative x, preserves sign if alpha is an odd integer; otherwise returns the principal value (positive result).
/// </summary>
internal static class PowTable
{
    private const int ExponentCount = 256;
    private const int ScaleCount = ExponentCount * 2;
    private const int SegmentCount = 1024;
    private const int CoefficientCount = 2;
    private const int FractionBitCount = 23;
    private const int SegmentShift = 13; // 23 fraction bits, the upper 10 select the segment
    private const int SegmentMask = (1 << SegmentShift) - 1;
    private const int CoefficientOffsetShift = SegmentShift - 1;
    private const int CoefficientOffsetMask = (SegmentCount - 1) * CoefficientCount;

    /// <summary>
    /// Creates the table of x^alpha.
    /// </summary>
    /// <param name="alpha">Exponent for x^alpha.</param>
    /// <returns>The table.</returns>
    public static float[] Create(float alpha)
    {
        // 2^(alpha * (expBits - 127)) for each expBits, for positive x and then for negative x, then the value and
        // slope of each mantissa segment.
        var table = new float[ScaleCount + (SegmentCount * CoefficientCount)];

        FillScales(table, alpha);
        FillSegments(table, alpha);

        return table;
    }

    /// <summary>
    /// Evaluates x^alpha.
    /// </summary>
    /// <param name="x">Input value, finite.</param>
    /// <param name="table">First value of the table of x^alpha.</param>
    /// <returns>Approximation of x^alpha.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Evaluate(float x, ref float table)
    {
        int bits = Unsafe.As<float, int>(ref x);
        float position = bits & SegmentMask;
        float scale = Unsafe.Add(ref table, (int)((uint)bits >> FractionBitCount));
        ref float coefficients = ref Unsafe.Add(ref table, ScaleCount + ((bits >> CoefficientOffsetShift) & CoefficientOffsetMask));

        return scale * (coefficients + (position * Unsafe.Add(ref coefficients, 1)));
    }

    /// <summary>
    /// Evaluates x^alpha for the first two components, each with its own alpha.
    /// </summary>
    /// <param name="x">Input values, finite.</param>
    /// <param name="tableX">First value of the table for the first component.</param>
    /// <param name="tableY">First value of the table for the second component.</param>
    /// <returns>Approximations of x^alpha, the other components set to 1.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Evaluate(Vector4 x, ref float tableX, ref float tableY)
    {
#if NETSTANDARD2_0
        return new(Evaluate(x.X, ref tableX), Evaluate(x.Y, ref tableY), 1f, 1f);
#else
        Vector128<int> bits = x.AsVector128().AsInt32();
        Vector128<int> scaleOffsets = GetScaleOffsets(bits);
        Vector128<int> coefficientOffsets = GetCoefficientOffsets(bits);

        ref float coefficientsX = ref Unsafe.Add(ref tableX, coefficientOffsets.GetElement(0));
        ref float coefficientsY = ref Unsafe.Add(ref tableY, coefficientOffsets.GetElement(1));

        Vector4 scale = new(
            Unsafe.Add(ref tableX, scaleOffsets.GetElement(0)),
            Unsafe.Add(ref tableY, scaleOffsets.GetElement(1)),
            1f,
            1f);
        Vector4 value = new(coefficientsX, coefficientsY, 1f, 1f);
        Vector4 slope = new(Unsafe.Add(ref coefficientsX, 1), Unsafe.Add(ref coefficientsY, 1), 0f, 0f);

        return scale * (value + (GetPositions(bits) * slope));
#endif
    }

    /// <summary>
    /// Evaluates x^alpha for the first three components, each with its own alpha.
    /// </summary>
    /// <param name="x">Input values, finite.</param>
    /// <param name="tableX">First value of the table for the first component.</param>
    /// <param name="tableY">First value of the table for the second component.</param>
    /// <param name="tableZ">First value of the table for the third component.</param>
    /// <returns>Approximations of x^alpha, the last component set to 1.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Evaluate(Vector4 x, ref float tableX, ref float tableY, ref float tableZ)
    {
#if NETSTANDARD2_0
        return new(Evaluate(x.X, ref tableX), Evaluate(x.Y, ref tableY), Evaluate(x.Z, ref tableZ), 1f);
#else
        Vector128<int> bits = x.AsVector128().AsInt32();
        Vector128<int> scaleOffsets = GetScaleOffsets(bits);
        Vector128<int> coefficientOffsets = GetCoefficientOffsets(bits);

        ref float coefficientsX = ref Unsafe.Add(ref tableX, coefficientOffsets.GetElement(0));
        ref float coefficientsY = ref Unsafe.Add(ref tableY, coefficientOffsets.GetElement(1));
        ref float coefficientsZ = ref Unsafe.Add(ref tableZ, coefficientOffsets.GetElement(2));

        Vector4 scale = new(
            Unsafe.Add(ref tableX, scaleOffsets.GetElement(0)),
            Unsafe.Add(ref tableY, scaleOffsets.GetElement(1)),
            Unsafe.Add(ref tableZ, scaleOffsets.GetElement(2)),
            1f);
        Vector4 value = new(coefficientsX, coefficientsY, coefficientsZ, 1f);
        Vector4 slope = new(
            Unsafe.Add(ref coefficientsX, 1),
            Unsafe.Add(ref coefficientsY, 1),
            Unsafe.Add(ref coefficientsZ, 1),
            0f);

        return scale * (value + (GetPositions(bits) * slope));
#endif
    }

    /// <summary>
    /// Evaluates x^alpha for each component, each with its own alpha.
    /// </summary>
    /// <param name="x">Input values, finite.</param>
    /// <param name="tableX">First value of the table for the first component.</param>
    /// <param name="tableY">First value of the table for the second component.</param>
    /// <param name="tableZ">First value of the table for the third component.</param>
    /// <param name="tableW">First value of the table for the fourth component.</param>
    /// <returns>Approximations of x^alpha.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Evaluate(Vector4 x, ref float tableX, ref float tableY, ref float tableZ, ref float tableW)
    {
#if NETSTANDARD2_0
        return new(
            Evaluate(x.X, ref tableX),
            Evaluate(x.Y, ref tableY),
            Evaluate(x.Z, ref tableZ),
            Evaluate(x.W, ref tableW));
#else
        Vector128<int> bits = x.AsVector128().AsInt32();
        Vector128<int> scaleOffsets = GetScaleOffsets(bits);
        Vector128<int> coefficientOffsets = GetCoefficientOffsets(bits);

        ref float coefficientsX = ref Unsafe.Add(ref tableX, coefficientOffsets.GetElement(0));
        ref float coefficientsY = ref Unsafe.Add(ref tableY, coefficientOffsets.GetElement(1));
        ref float coefficientsZ = ref Unsafe.Add(ref tableZ, coefficientOffsets.GetElement(2));
        ref float coefficientsW = ref Unsafe.Add(ref tableW, coefficientOffsets.GetElement(3));

        Vector4 scale = new(
            Unsafe.Add(ref tableX, scaleOffsets.GetElement(0)),
            Unsafe.Add(ref tableY, scaleOffsets.GetElement(1)),
            Unsafe.Add(ref tableZ, scaleOffsets.GetElement(2)),
            Unsafe.Add(ref tableW, scaleOffsets.GetElement(3)));
        Vector4 value = new(coefficientsX, coefficientsY, coefficientsZ, coefficientsW);
        Vector4 slope = new(
            Unsafe.Add(ref coefficientsX, 1),
            Unsafe.Add(ref coefficientsY, 1),
            Unsafe.Add(ref coefficientsZ, 1),
            Unsafe.Add(ref coefficientsW, 1));

        return scale * (value + (GetPositions(bits) * slope));
#endif
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> GetScaleOffsets(in Vector128<int> bits)
        => Vector128.ShiftRightLogical(bits, FractionBitCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> GetCoefficientOffsets(in Vector128<int> bits)
    {
        Vector128<int> segmentOffsets = Vector128.ShiftRightLogical(bits, CoefficientOffsetShift) & Vector128.Create(CoefficientOffsetMask);

        return segmentOffsets + Vector128.Create(ScaleCount);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 GetPositions(in Vector128<int> bits)
        => Vector128.ConvertToSingle(bits & Vector128.Create(SegmentMask)).AsVector4();
#endif

    private static void FillScales(float[] table, float alpha)
    {
        bool isOddInteger = Math.Abs(alpha % 2f) == 1f;

        for (int expBits = 0; expBits < ExponentCount; expBits++)
        {
            float scale = MathF.Pow(2f, alpha * (expBits - 127));

            if (expBits == 0)
            {
                scale = (alpha == 0f) ? 1f : 0f;
            }

            table[expBits] = scale;
            table[ExponentCount + expBits] = isOddInteger ? -scale : scale;
        }
    }

    // Each segment takes the value of m^alpha at both of its ends.
    private static void FillSegments(float[] table, float alpha)
    {
        const float segmentWidth = 1f / SegmentCount;
        const float unit = 1f / (1 << SegmentShift);

        float startValue = 1f;

        for (int segment = 0; segment < SegmentCount; segment++)
        {
            float endValue = MathF.Pow(1f + ((segment + 1) * segmentWidth), alpha);
            int offset = ScaleCount + (segment * CoefficientCount);

            table[offset] = startValue;
            table[offset + 1] = (endValue - startValue) * unit;

            startValue = endValue;
        }
    }
}
