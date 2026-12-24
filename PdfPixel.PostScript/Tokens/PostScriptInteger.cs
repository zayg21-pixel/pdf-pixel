namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Integer number token.
/// </summary>
public sealed class PostScriptInteger : PostScriptNumber
{
    /// <summary>
    /// Initializes the integer token with the specified value.
    /// </summary>
    /// <param name="value">The value to represent.</param>
    public PostScriptInteger(int value) => IntegerValue = value;

    /// <summary>
    /// Gets the value of the integer.
    /// </summary>
    public int IntegerValue { get; }

    /// <inheritdoc />
    public override float Number => IntegerValue;

    /// <inheritdoc />
    public override string ToString() => "Integer: " + IntegerValue.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public override bool EqualsToken(PostScriptToken other)
    {
        if (other is PostScriptInteger integer)
        {
            return IntegerValue == integer.IntegerValue;
        }

        return base.EqualsToken(other);
    }

    /// <inheritdoc />
    public override int CompareToToken(PostScriptToken? other)
    {
        if (other is PostScriptInteger integer)
        {
            return IntegerValue.CompareTo(integer.IntegerValue);
        }

        return base.CompareToToken(other);
    }

    /// <summary>
    /// Applies the PostScript 'and' operator to two integers using bitwise AND.
    /// </summary>
    /// <param name="other">The right-hand integer operand.</param>
    /// <returns>A new <see cref="PostScriptInteger"/> containing the bitwise AND result.</returns>
    public override PostScriptToken? LogicalAnd(PostScriptToken? other)
    {
        if (other is not PostScriptInteger right)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "bitwise AND of an integer and another type: " + other);
        }

        return new PostScriptInteger(IntegerValue & right.IntegerValue);
    }

    /// <summary>
    /// Applies the PostScript 'or' operator to two integers using bitwise OR.
    /// </summary>
    /// <param name="other">The right-hand integer operand.</param>
    /// <returns>A new <see cref="PostScriptInteger"/> containing the bitwise OR result.</returns>
    public override PostScriptToken? LogicalOr(PostScriptToken? other)
    {
        if (other is not PostScriptInteger right)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "bitwise OR of an integer and another type: " + other);
        }

        return new PostScriptInteger(IntegerValue | right.IntegerValue);
    }

    /// <summary>
    /// Applies the PostScript 'xor' operator to two integers using bitwise XOR.
    /// </summary>
    /// <param name="other">The right-hand integer operand.</param>
    /// <returns>A new <see cref="PostScriptInteger"/> containing the bitwise XOR result.</returns>
    public override PostScriptToken? LogicalXor(PostScriptToken? other)
    {
        if (other is not PostScriptInteger right)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "bitwise XOR of an integer and another type: " + other);
        }

        return new PostScriptInteger(IntegerValue ^ right.IntegerValue);
    }

    /// <summary>
    /// Applies the PostScript 'not' operator, returning the bitwise complement of the integer.
    /// </summary>
    /// <returns>A new <see cref="PostScriptInteger"/> containing the bitwise NOT result.</returns>
    public override PostScriptToken LogicalNot() => new PostScriptInteger(~IntegerValue);
}
