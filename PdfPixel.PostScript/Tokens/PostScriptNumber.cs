using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class of the number tokens, <see cref="PostScriptInteger"/> and <see cref="PostScriptReal"/>.
/// An integer and a real number of the same value are equal.
/// </summary>
public abstract class PostScriptNumber : PostScriptToken
{
    /// <summary>
    /// Gets the value as a real number. Integers above 16777216 are rounded.
    /// </summary>
    public abstract float Number { get; }

    /// <summary>
    /// Returns true when <paramref name="other"/> is a number of the same value.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptNumber number && Number.Equals(number.Number);

    /// <summary>
    /// Returns a hash code derived from the numeric value.
    /// </summary>
    public override int GetHashCode() => Number.GetHashCode();

    /// <summary>
    /// Compares this token's value to another numeric token's value. Throws if <paramref name="other"/> is not a numeric token.
    /// </summary>
    /// <param name="other">The token to compare against.</param>
    /// <returns>A negative value, zero, or a positive value indicating relative ordering.</returns>
    public override int CompareToToken(PostScriptToken? other)
    {
        if (other == null)
        {
            return 1;
        }

        if (other is not PostScriptNumber number)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "comparison of a number and another type: " + other);
        }

        return Number.CompareTo(number.Number);
    }

    /// <summary>
    /// Applies the PostScript 'add' operator. The sum of two integers is an integer when it is within the integer range.
    /// </summary>
    public static PostScriptNumber operator +(PostScriptNumber left, PostScriptNumber right)
    {
        if (left is PostScriptInteger leftInteger && right is PostScriptInteger rightInteger)
        {
            int? sum = PostScriptMath.Add(leftInteger.IntegerValue, rightInteger.IntegerValue);

            if (sum != null)
            {
                return new PostScriptInteger(sum.Value);
            }
        }

        return new PostScriptReal(GetReal(left) + GetReal(right));
    }

    /// <summary>
    /// Applies the PostScript 'sub' operator. The difference of two integers is an integer when it is within the integer range.
    /// </summary>
    public static PostScriptNumber operator -(PostScriptNumber left, PostScriptNumber right)
    {
        if (left is PostScriptInteger leftInteger && right is PostScriptInteger rightInteger)
        {
            int? difference = PostScriptMath.Subtract(leftInteger.IntegerValue, rightInteger.IntegerValue);

            if (difference != null)
            {
                return new PostScriptInteger(difference.Value);
            }
        }

        return new PostScriptReal(GetReal(left) - GetReal(right));
    }

    /// <summary>
    /// Applies the PostScript 'mul' operator. The product of two integers is an integer when it is within the integer range.
    /// </summary>
    public static PostScriptNumber operator *(PostScriptNumber left, PostScriptNumber right)
    {
        if (left is PostScriptInteger leftInteger && right is PostScriptInteger rightInteger)
        {
            int? product = PostScriptMath.Multiply(leftInteger.IntegerValue, rightInteger.IntegerValue);

            if (product != null)
            {
                return new PostScriptInteger(product.Value);
            }
        }

        return new PostScriptReal(GetReal(left) * GetReal(right));
    }

    /// <summary>
    /// Applies the PostScript 'div' operator. The quotient is a real number, also for two integers.
    /// </summary>
    public static PostScriptNumber operator /(PostScriptNumber left, PostScriptNumber right) => new PostScriptReal(GetReal(left) / GetReal(right));

    /// <summary>
    /// Applies the PostScript 'mod' operator. Throws when an operand is not an integer or <paramref name="right"/> is zero.
    /// </summary>
    public static PostScriptNumber operator %(PostScriptNumber left, PostScriptNumber right)
    {
        if (left is not PostScriptInteger leftInteger || right is not PostScriptInteger rightInteger)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "operands are not integers: " + left + ", " + right);
        }

        int? remainder = PostScriptMath.Remainder(leftInteger.IntegerValue, rightInteger.IntegerValue);

        if (remainder == null)
        {
            throw new PostScriptException(PostScriptError.UndefinedResult, "division by zero");
        }

        return new PostScriptInteger(remainder.Value);
    }

    /// <summary>
    /// Applies the PostScript 'neg' operator. The negative of an integer is an integer when it is within the integer range.
    /// </summary>
    public static PostScriptNumber operator -(PostScriptNumber operand)
    {
        if (operand is PostScriptInteger integer)
        {
            int? negative = PostScriptMath.Negate(integer.IntegerValue);

            if (negative != null)
            {
                return new PostScriptInteger(negative.Value);
            }
        }

        return new PostScriptReal(-GetReal(operand));
    }

    /// <summary>
    /// Applies the PostScript 'cvi' operator, removing the fractional part of a real number.
    /// Throws when the number is outside the integer range.
    /// </summary>
    public static explicit operator int(PostScriptNumber operand)
    {
        if (operand is PostScriptInteger integer)
        {
            return integer.IntegerValue;
        }

        int? value = PostScriptMath.ToInteger(GetReal(operand));

        if (value == null)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "real number outside the integer range: " + operand);
        }

        return value.Value;
    }

    private static float GetReal(PostScriptNumber? operand) => operand?.Number ?? throw new ArgumentNullException(nameof(operand));
}
