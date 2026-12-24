using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Procedure ( { ... } ): an executable array.
/// </summary>
public sealed class PostScriptProcedure : PostScriptComposite, IPostScriptCollection
{
    private readonly PostScriptArrayValue _value;
    private readonly int _length;

    /// <summary>
    /// Initializes the procedure with the tokens of its body.
    /// </summary>
    /// <param name="tokens">The tokens in their order, not copied.</param>
    public PostScriptProcedure(PostScriptToken[] tokens)
    {
        if (tokens == null)
        {
            throw new ArgumentNullException(nameof(tokens));
        }

        _value = new PostScriptArrayValue(tokens);
        _length = tokens.Length;
        Items = tokens;
    }

    internal PostScriptProcedure(PostScriptArrayValue value, int length)
    {
        _value = value;
        _length = length;
        Items = new ArraySegment<PostScriptToken>(value.Elements, 0, length);
    }

    /// <summary>
    /// Gets the tokens that make up the body of this procedure.
    /// </summary>
    public Span<PostScriptToken> Tokens => _value.Elements.AsSpan(0, _length);

    /// <summary>
    /// Gets the procedure body as a read-only list, satisfying <see cref="IPostScriptCollection"/>.
    /// </summary>
    public IReadOnlyList<PostScriptToken> Items { get; }

    /// <inheritdoc />
    public override PostScriptValue SharedValue => _value;

    /// <summary>
    /// Returns a diagnostic string showing the token count and current access level.
    /// </summary>
    public override string ToString() => "Procedure(count=" + _length + ", access=" + AccessLevel + ")";

    /// <summary>
    /// Returns true only when <paramref name="other"/> is a procedure of the same length sharing the tokens of this one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other is PostScriptProcedure procedure
            && ReferenceEquals(_value, procedure._value)
            && _length == procedure._length;
    }

    /// <summary>
    /// Returns a hash code based on the identity of the tokens.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(_value);

    /// <summary>
    /// Returns the token at an index of the body.
    /// </summary>
    /// <param name="keyOrIndex">The zero-based index, an integer.</param>
    /// <returns>The token.</returns>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);
        return Tokens[GetIndex(keyOrIndex)];
    }

    /// <summary>
    /// Replaces the token at an index of the body.
    /// </summary>
    /// <param name="keyOrIndex">The zero-based index, an integer.</param>
    /// <param name="value">The new token.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        Tokens[GetIndex(keyOrIndex)] = value;
    }

    private int GetIndex(PostScriptToken token)
    {
        if (token is not PostScriptInteger integer)
        {
            throw new InvalidOperationException("typecheck: procedure index must be integer");
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= _length)
        {
            throw new InvalidOperationException("rangecheck: procedure index out of range");
        }

        return index;
    }
}
