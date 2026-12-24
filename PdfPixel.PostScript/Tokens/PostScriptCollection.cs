using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class of the objects that hold an ordered sequence of objects: arrays and procedures.
/// </summary>
public abstract class PostScriptCollection : PostScriptComposite
{
    private readonly int _length;

    private protected PostScriptCollection(PostScriptArrayValue value, int length)
    {
        Value = value;
        _length = length;
    }

    /// <summary>
    /// Gets the elements.
    /// </summary>
    public Span<PostScriptToken> Elements => Value.Elements.AsSpan(0, _length);

    /// <inheritdoc />
    public override PostScriptValue SharedValue => Value;

    private protected PostScriptArrayValue Value { get; }

    /// <summary>
    /// Returns true only when <paramref name="other"/> has the same length and shares the elements of this one.
    /// An array and a procedure can be equal.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other is PostScriptCollection collection
            && ReferenceEquals(Value, collection.Value)
            && _length == collection._length;
    }

    /// <summary>
    /// Returns a hash code based on the identity of the elements.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(Value);

    /// <summary>
    /// Returns the element at an index.
    /// </summary>
    /// <param name="keyOrIndex">The zero-based index, an integer.</param>
    /// <returns>The element.</returns>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);
        return Elements[GetIndex(keyOrIndex, _length)];
    }

    /// <summary>
    /// Replaces the element at an index.
    /// </summary>
    /// <param name="keyOrIndex">The zero-based index, an integer.</param>
    /// <param name="value">The new element.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        Elements[GetIndex(keyOrIndex, _length)] = value;
    }
}
