using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx;

/// <summary>
/// Integer rounding and logarithm helpers for the JPEG 2000 grid arithmetic.
/// </summary>
internal static class JpxIntegerMath
{
    /// <summary>
    /// Divides a non-negative <paramref name="value"/> by <paramref name="divisor"/>, rounding towards positive infinity.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CeilDivide(int value, int divisor) => (value + divisor - 1) / divisor;

    /// <summary>
    /// Divides a non-negative <paramref name="value"/> by <paramref name="divisor"/>, rounding towards positive infinity.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long CeilDivide(long value, long divisor) => (value + divisor - 1) / divisor;

    /// <summary>
    /// Divides <paramref name="value"/> by a positive <paramref name="divisor"/>, rounding towards negative infinity.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FloorDivide(int value, int divisor)
    {
        int quotient = value / divisor;

        if (value < 0 && quotient * divisor != value)
        {
            quotient--;
        }

        return quotient;
    }

    /// <summary>
    /// Rounds <paramref name="value"/> down to a multiple of a positive <paramref name="multiple"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FloorToMultiple(int value, int multiple) => FloorDivide(value, multiple) * multiple;

    /// <summary>
    /// Divides <paramref name="value"/> by 2^<paramref name="shift"/>, rounding towards positive infinity.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int CeilShift(int value, int shift)
    {
        if (shift <= 0)
        {
            return value;
        }

        int divisor = 1 << shift;

        if (value >= 0)
        {
            return (value + divisor - 1) >> shift;
        }

        return -((-value) >> shift);
    }

    /// <summary>
    /// Returns the floor of the base-2 logarithm of a positive <paramref name="value"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FloorLog2(int value)
    {
        int result = 0;

        while (value > 1)
        {
            value >>= 1;
            result++;
        }

        return result;
    }
}
