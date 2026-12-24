using System;

namespace PdfPixel.PostScript;

/// <summary>
/// Number operations with the semantics of the PostScript operators.
/// </summary>
internal static class PostScriptMath
{
    /// <summary>
    /// Adds two integers.
    /// </summary>
    /// <param name="left">The first integer.</param>
    /// <param name="right">The second integer.</param>
    /// <returns>The sum; null when it is outside the integer range.</returns>
    public static int? Add(int left, int right)
    {
        int sum = unchecked(left + right);
        bool hasOverflow = (left < 0) == (right < 0) && (sum < 0) != (left < 0);

        return hasOverflow ? null : sum;
    }

    /// <summary>
    /// Subtracts two integers.
    /// </summary>
    /// <param name="left">The integer to subtract from.</param>
    /// <param name="right">The integer to subtract.</param>
    /// <returns>The difference; null when it is outside the integer range.</returns>
    public static int? Subtract(int left, int right)
    {
        int difference = unchecked(left - right);
        bool hasOverflow = (left < 0) != (right < 0) && (difference < 0) != (left < 0);

        return hasOverflow ? null : difference;
    }

    /// <summary>
    /// Multiplies two integers.
    /// </summary>
    /// <param name="left">The first integer.</param>
    /// <param name="right">The second integer.</param>
    /// <returns>The product; null when it is outside the integer range.</returns>
    public static int? Multiply(int left, int right)
    {
        if (left == 0 || right == 0)
        {
            return 0;
        }

        // The division below fails for the smallest integer divided by -1.
        if (right == -1)
        {
            return Negate(left);
        }

        int product = unchecked(left * right);
        bool hasOverflow = product / right != left;

        return hasOverflow ? null : product;
    }

    /// <summary>
    /// Divides two integers, removing the fractional part of the quotient.
    /// </summary>
    /// <param name="left">The integer to divide.</param>
    /// <param name="right">The integer to divide by.</param>
    /// <returns>The quotient; null when dividing by zero or when it is outside the integer range.</returns>
    public static int? Divide(int left, int right)
    {
        if (right == 0)
        {
            return null;
        }

        if (right == -1)
        {
            return Negate(left);
        }

        return left / right;
    }

    /// <summary>
    /// Returns the remainder of the division of two integers, with the sign of the first.
    /// </summary>
    /// <param name="left">The integer to divide.</param>
    /// <param name="right">The integer to divide by.</param>
    /// <returns>The remainder; null when dividing by zero.</returns>
    public static int? Remainder(int left, int right)
    {
        if (right == 0)
        {
            return null;
        }

        // The remainder operation fails for the smallest integer divided by -1.
        if (right == -1)
        {
            return 0;
        }

        return left % right;
    }

    /// <summary>
    /// Negates an integer.
    /// </summary>
    /// <param name="value">The integer to negate.</param>
    /// <returns>The negative; null when it is outside the integer range.</returns>
    public static int? Negate(int value)
    {
        if (value == int.MinValue)
        {
            return null;
        }

        return -value;
    }

    /// <summary>
    /// Returns the absolute value of an integer.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <returns>The absolute value; null when it is outside the integer range.</returns>
    public static int? Absolute(int value)
    {
        if (value < 0)
        {
            return Negate(value);
        }

        return value;
    }

    /// <summary>
    /// Shifts the bits of an integer. Bits shifted in are zeros, whatever the direction and the sign.
    /// </summary>
    /// <param name="value">The integer to shift.</param>
    /// <param name="shift">Number of bits to shift by, to the left when positive.</param>
    /// <returns>The shifted integer.</returns>
    public static int Shift(int value, int shift)
    {
        if (shift <= -32 || shift >= 32)
        {
            return 0;
        }

        var bits = (uint)value;

        if (shift < 0)
        {
            return (int)(bits >> -shift);
        }

        return (int)(bits << shift);
    }

    /// <summary>
    /// Converts a real number to an integer, removing its fractional part.
    /// </summary>
    /// <param name="value">The number to convert.</param>
    /// <returns>The integer; null when the number is outside the integer range.</returns>
    public static int? ToInteger(float value)
    {
        // Both limits are powers of two, exact as float.
        if (value >= -2147483648f && value < 2147483648f)
        {
            return (int)value;
        }

        return null;
    }

    /// <summary>
    /// Rounds a real number to the nearest integer value, the greater one when two are equally close.
    /// </summary>
    /// <param name="value">The number to round.</param>
    /// <returns>The rounded number.</returns>
    public static float Round(float value)
    {
        // Adding 0.5 to the value itself would round the sum.
        float floor = MathF.Floor(value);

        if (value - floor >= 0.5f)
        {
            return floor + 1f;
        }

        return floor;
    }
}
