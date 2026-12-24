using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Compiler;

/// <summary>
/// Operand of a PostScript function: an integer, a real number or a boolean.
/// An operation on operands of the wrong type, or without a result, gives an invalid operand.
/// </summary>
public readonly struct PostScriptInstructionOperand : IEquatable<PostScriptInstructionOperand>
{
    // The type in the high half. The low half holds the bits of the integer or of the real number,
    // 1 or 0 for a boolean.
    private readonly long _bits;

    private PostScriptInstructionOperand(PostScriptInstructionOperandType type, int valueBits)
        => _bits = ((long)type << 32) | (uint)valueBits;

    /// <summary>
    /// Gets the result of a failed operation.
    /// </summary>
    public static PostScriptInstructionOperand Invalid => new(PostScriptInstructionOperandType.Invalid, valueBits: 0);

    /// <summary>
    /// Gets the type of the operand.
    /// </summary>
    public PostScriptInstructionOperandType Type => (PostScriptInstructionOperandType)(int)(_bits >> 32);

    /// <summary>
    /// Gets a value indicating whether the operand is true or a number other than zero.
    /// </summary>
    public bool IsTrue => Real != 0f;

    /// <summary>
    /// Gets the value of an integer.
    /// </summary>
    public int Integer => (int)_bits;

    /// <summary>
    /// Gets the value as a real number, 1 or 0 for a boolean.
    /// </summary>
    public float Real
    {
        get
        {
            var valueBits = (int)_bits;

            if (Type == PostScriptInstructionOperandType.Real)
            {
                return Unsafe.As<int, float>(ref valueBits);
            }

            return valueBits;
        }
    }

    /// <summary>
    /// Creates an integer.
    /// </summary>
    /// <param name="value">Value of the operand.</param>
    /// <returns>The operand.</returns>
    public static PostScriptInstructionOperand FromInteger(int value)
        => new(PostScriptInstructionOperandType.Integer, value);

    /// <summary>
    /// Creates a real number.
    /// </summary>
    /// <param name="value">Value of the operand.</param>
    /// <returns>The operand.</returns>
    public static PostScriptInstructionOperand FromReal(float value)
        => new(PostScriptInstructionOperandType.Real, Unsafe.As<float, int>(ref value));

    /// <summary>
    /// Creates a boolean.
    /// </summary>
    /// <param name="value">Value of the operand.</param>
    /// <returns>The operand.</returns>
    public static PostScriptInstructionOperand FromBoolean(bool value)
        => new(PostScriptInstructionOperandType.Boolean, value ? 1 : 0);

    /// <summary>
    /// Returns whether both operands are integers.
    /// </summary>
    public static bool AreIntegers(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        return left.Type == PostScriptInstructionOperandType.Integer
            && right.Type == PostScriptInstructionOperandType.Integer;
    }

    /// <summary>
    /// Runs the add operator.
    /// </summary>
    public static PostScriptInstructionOperand operator +(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            int? sum = PostScriptMath.Add(left.Integer, right.Integer);

            if (sum != null)
            {
                return FromInteger(sum.Value);
            }
        }

        return (AreNumbers(left, right)) ? FromReal(left.Real + right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the sub operator.
    /// </summary>
    public static PostScriptInstructionOperand operator -(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            int? difference = PostScriptMath.Subtract(left.Integer, right.Integer);

            if (difference != null)
            {
                return FromInteger(difference.Value);
            }
        }

        return (AreNumbers(left, right)) ? FromReal(left.Real - right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the mul operator.
    /// </summary>
    public static PostScriptInstructionOperand operator *(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            int? product = PostScriptMath.Multiply(left.Integer, right.Integer);

            if (product != null)
            {
                return FromInteger(product.Value);
            }
        }

        return (AreNumbers(left, right)) ? FromReal(left.Real * right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the div operator.
    /// </summary>
    public static PostScriptInstructionOperand operator /(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
        => (AreNumbers(left, right)) ? FromReal(left.Real / right.Real) : Invalid;

    /// <summary>
    /// Runs the idiv operator.
    /// </summary>
    public static PostScriptInstructionOperand DivideIntegers(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        int? quotient = (AreIntegers(left, right)) ? PostScriptMath.Divide(left.Integer, right.Integer) : null;
        return (quotient == null) ? Invalid : FromInteger(quotient.Value);
    }

    /// <summary>
    /// Runs the mod operator.
    /// </summary>
    public static PostScriptInstructionOperand operator %(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        int? remainder = (AreIntegers(left, right)) ? PostScriptMath.Remainder(left.Integer, right.Integer) : null;
        return (remainder == null) ? Invalid : FromInteger(remainder.Value);
    }

    /// <summary>
    /// Runs the exp operator.
    /// </summary>
    public static PostScriptInstructionOperand Power(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
        => (AreNumbers(left, right)) ? FromReal(MathF.Pow(left.Real, right.Real)) : Invalid;

    /// <summary>
    /// Runs the atan operator.
    /// </summary>
    public static PostScriptInstructionOperand ArcTangent(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (!AreNumbers(left, right))
        {
            return Invalid;
        }

        float degrees = MathF.Atan2(left.Real, right.Real) * (180f / MathF.PI);
        return FromReal((degrees + 360f) % 360f);
    }

    /// <summary>
    /// Runs the bitshift operator.
    /// </summary>
    public static PostScriptInstructionOperand Shift(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
        => (AreIntegers(left, right)) ? FromInteger(PostScriptMath.Shift(left.Integer, right.Integer)) : Invalid;

    /// <summary>
    /// Runs the and operator.
    /// </summary>
    public static PostScriptInstructionOperand operator &(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromInteger(left.Integer & right.Integer);
        }

        return (AreBooleans(left, right)) ? FromBoolean(left.IsTrue && right.IsTrue) : Invalid;
    }

    /// <summary>
    /// Runs the or operator.
    /// </summary>
    public static PostScriptInstructionOperand operator |(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromInteger(left.Integer | right.Integer);
        }

        return (AreBooleans(left, right)) ? FromBoolean(left.IsTrue || right.IsTrue) : Invalid;
    }

    /// <summary>
    /// Runs the xor operator.
    /// </summary>
    public static PostScriptInstructionOperand operator ^(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromInteger(left.Integer ^ right.Integer);
        }

        return (AreBooleans(left, right)) ? FromBoolean(left.IsTrue != right.IsTrue) : Invalid;
    }

    /// <summary>
    /// Runs the eq operator. Operands of different types are not equal, except an integer and a real number of the same value.
    /// </summary>
    public static bool operator ==(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return left.Integer == right.Integer;
        }

        if (AreNumbers(left, right))
        {
            return left.Real == right.Real;
        }

        return AreBooleans(left, right) && left.Integer == right.Integer;
    }

    /// <summary>
    /// Runs the ne operator.
    /// </summary>
    public static bool operator !=(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right) => !(left == right);

    /// <summary>
    /// Runs the gt operator.
    /// </summary>
    public static PostScriptInstructionOperand operator >(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromBoolean(left.Integer > right.Integer);
        }

        return (AreNumbers(left, right)) ? FromBoolean(left.Real > right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the ge operator.
    /// </summary>
    public static PostScriptInstructionOperand operator >=(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromBoolean(left.Integer >= right.Integer);
        }

        return (AreNumbers(left, right)) ? FromBoolean(left.Real >= right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the lt operator.
    /// </summary>
    public static PostScriptInstructionOperand operator <(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromBoolean(left.Integer < right.Integer);
        }

        return (AreNumbers(left, right)) ? FromBoolean(left.Real < right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the le operator.
    /// </summary>
    public static PostScriptInstructionOperand operator <=(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        if (AreIntegers(left, right))
        {
            return FromBoolean(left.Integer <= right.Integer);
        }

        return (AreNumbers(left, right)) ? FromBoolean(left.Real <= right.Real) : Invalid;
    }

    /// <summary>
    /// Runs the neg operator.
    /// </summary>
    public static PostScriptInstructionOperand operator -(in PostScriptInstructionOperand operand)
    {
        if (operand.Type == PostScriptInstructionOperandType.Integer)
        {
            int? negative = PostScriptMath.Negate(operand.Integer);

            if (negative != null)
            {
                return FromInteger(negative.Value);
            }
        }

        return (IsNumber(operand)) ? FromReal(-operand.Real) : Invalid;
    }

    /// <summary>
    /// Runs the not operator.
    /// </summary>
    public static PostScriptInstructionOperand operator !(in PostScriptInstructionOperand operand)
    {
        if (operand.Type == PostScriptInstructionOperandType.Integer)
        {
            return FromInteger(~operand.Integer);
        }

        return (operand.Type == PostScriptInstructionOperandType.Boolean) ? FromBoolean(!operand.IsTrue) : Invalid;
    }

    /// <inheritdoc />
    public bool Equals(PostScriptInstructionOperand other) => this == other;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is PostScriptInstructionOperand other && this == other;

    /// <inheritdoc />
    public override int GetHashCode() => Real.GetHashCode();

    /// <summary>
    /// Runs the abs operator.
    /// </summary>
    public PostScriptInstructionOperand Absolute()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            int? absolute = PostScriptMath.Absolute(Integer);

            if (absolute != null)
            {
                return FromInteger(absolute.Value);
            }
        }

        return (IsNumber(this)) ? FromReal(MathF.Abs(Real)) : Invalid;
    }

    /// <summary>
    /// Runs the ceiling operator.
    /// </summary>
    public PostScriptInstructionOperand Ceiling()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            return this;
        }

        return (Type == PostScriptInstructionOperandType.Real) ? FromReal(MathF.Ceiling(Real)) : Invalid;
    }

    /// <summary>
    /// Runs the floor operator.
    /// </summary>
    public PostScriptInstructionOperand Floor()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            return this;
        }

        return (Type == PostScriptInstructionOperandType.Real) ? FromReal(MathF.Floor(Real)) : Invalid;
    }

    /// <summary>
    /// Runs the round operator.
    /// </summary>
    public PostScriptInstructionOperand Round()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            return this;
        }

        return (Type == PostScriptInstructionOperandType.Real) ? FromReal(PostScriptMath.Round(Real)) : Invalid;
    }

    /// <summary>
    /// Runs the truncate operator.
    /// </summary>
    public PostScriptInstructionOperand Truncate()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            return this;
        }

        return (Type == PostScriptInstructionOperandType.Real) ? FromReal(MathF.Truncate(Real)) : Invalid;
    }

    /// <summary>
    /// Runs the cvi operator.
    /// </summary>
    public PostScriptInstructionOperand ToInteger()
    {
        if (Type == PostScriptInstructionOperandType.Integer)
        {
            return this;
        }

        int? integer = (Type == PostScriptInstructionOperandType.Real) ? PostScriptMath.ToInteger(Real) : null;
        return (integer == null) ? Invalid : FromInteger(integer.Value);
    }

    /// <summary>
    /// Runs the cvr operator.
    /// </summary>
    public PostScriptInstructionOperand ToReal() => (IsNumber(this)) ? FromReal(Real) : Invalid;

    /// <summary>
    /// Runs the sqrt operator.
    /// </summary>
    public PostScriptInstructionOperand SquareRoot() => (IsNumber(this)) ? FromReal(MathF.Sqrt(Real)) : Invalid;

    /// <summary>
    /// Runs the sin operator.
    /// </summary>
    public PostScriptInstructionOperand Sine() => (IsNumber(this)) ? FromReal(MathF.Sin(Real * (MathF.PI / 180f))) : Invalid;

    /// <summary>
    /// Runs the cos operator.
    /// </summary>
    public PostScriptInstructionOperand Cosine() => (IsNumber(this)) ? FromReal(MathF.Cos(Real * (MathF.PI / 180f))) : Invalid;

    /// <summary>
    /// Runs the ln operator.
    /// </summary>
    public PostScriptInstructionOperand NaturalLogarithm() => (IsNumber(this)) ? FromReal(MathF.Log(Real)) : Invalid;

    /// <summary>
    /// Runs the log operator.
    /// </summary>
    public PostScriptInstructionOperand CommonLogarithm() => (IsNumber(this)) ? FromReal(MathF.Log10(Real)) : Invalid;

    private static bool AreBooleans(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
    {
        return left.Type == PostScriptInstructionOperandType.Boolean
            && right.Type == PostScriptInstructionOperandType.Boolean;
    }

    private static bool IsNumber(in PostScriptInstructionOperand operand)
    {
        return operand.Type == PostScriptInstructionOperandType.Real
            || operand.Type == PostScriptInstructionOperandType.Integer;
    }

    private static bool AreNumbers(in PostScriptInstructionOperand left, in PostScriptInstructionOperand right)
        => IsNumber(left) && IsNumber(right);
}
