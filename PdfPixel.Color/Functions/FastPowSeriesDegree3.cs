using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Functions;

/// <summary>
/// Piecewise cubic approximation of x^alpha for positive finite floats, using exponent/mantissa split and a lookup table.
/// Cache-friendly and vectorization-friendly. Construct once per alpha and reuse.
/// </summary>
public sealed class FastPowSeriesDegree3
{
    private const int ScaleCount = 256;
    private const int SegmentCount = 64;
    private const int CoefficientCount = 4;
    private const int SegmentShift = 17; // 23 fraction bits, the upper 6 select the segment
    private const int SegmentMask = (1 << SegmentShift) - 1;
    private const int CoefficientOffsetShift = SegmentShift - 2;
    private const int CoefficientOffsetMask = (SegmentCount - 1) * CoefficientCount;

    // 2^(alpha * (expBits - 127)) for each expBits, then the cubic of each mantissa segment, lowest degree first.
    private readonly float[] _table = new float[ScaleCount + (SegmentCount * CoefficientCount)];
    private readonly bool _isOddIntegerAlpha;

    /// <summary>
    /// Initialize the piecewise cubic approximation for the given alpha.
    /// </summary>
    /// <param name="alpha">Exponent for x^alpha.</param>
    public FastPowSeriesDegree3(float alpha)
    {
        FillScales(alpha);
        FillSegments(alpha);

        // Determine if alpha is an odd integer
        var intAlpha = (int)alpha;
        _isOddIntegerAlpha = alpha == intAlpha && (intAlpha & 1) == 1;
    }

    /// <summary>
    /// Evaluate x^alpha for positive finite floats using the cached lookup table.
    /// For negative x, preserves sign if alpha is an odd integer; otherwise returns the principal value (positive result).
    /// </summary>
    /// <param name="x">Input value. Should be a positive finite float for optimal accuracy.</param>
    /// <returns>Approximation of x^alpha.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x)
    {
        // Extract bits of x
        int bits = Unsafe.As<float, int>(ref x);

        // Use absolute value bits for exponent/mantissa extraction
        int absBits = bits & 0x7FFFFFFF;

        // Position in the segment, in units of the last mantissa bit
        float t = absBits & SegmentMask;

        ref float table = ref MemoryMarshal.GetReference(_table.AsSpan());
        ref float coefficients = ref Unsafe.Add(ref table, ScaleCount + ((absBits >> CoefficientOffsetShift) & CoefficientOffsetMask));
        float scale = Unsafe.Add(ref table, absBits >> 23);

        float lower = coefficients + (t * Unsafe.Add(ref coefficients, 1));
        float upper = Unsafe.Add(ref coefficients, 2) + (t * Unsafe.Add(ref coefficients, 3));
        float result = scale * (lower + (t * t * upper));

        // Only preserve sign for odd integer alpha
        if (bits < 0 && _isOddIntegerAlpha)
        {
            return -result;
        }

        return result;
    }

    private void FillScales(float alpha)
    {
        _table[0] = (alpha == 0f) ? 1f : 0f;

        for (int expBits = 1; expBits < ScaleCount; expBits++)
        {
            _table[expBits] = MathF.Pow(2f, alpha * (expBits - 127));
        }
    }

    // Cubic Hermite: each segment takes the value and slope of m^alpha at both of its ends.
    private void FillSegments(float alpha)
    {
        const float segmentWidth = 1f / SegmentCount;
        const float unit = 1f / (1 << SegmentShift);

        float startValue = 1f;
        float startSlope = alpha * segmentWidth;

        for (int segment = 0; segment < SegmentCount; segment++)
        {
            float end = 1f + ((segment + 1) * segmentWidth);
            float endValue = MathF.Pow(end, alpha);
            float endSlope = alpha * endValue / end * segmentWidth;
            float difference = endValue - startValue;
            int offset = ScaleCount + (segment * CoefficientCount);

            _table[offset] = startValue;
            _table[offset + 1] = startSlope * unit;
            _table[offset + 2] = ((3f * difference) - (2f * startSlope) - endSlope) * unit * unit;
            _table[offset + 3] = (startSlope + endSlope - (2f * difference)) * unit * unit * unit;

            startValue = endValue;
            startSlope = endSlope;
        }
    }
}
