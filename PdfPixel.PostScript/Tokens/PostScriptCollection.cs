using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class of the objects that hold an ordered sequence of objects: arrays and procedures.
/// </summary>
public abstract class PostScriptCollection : PostScriptSequence
{
    private protected PostScriptCollection(PostScriptToken[] elements)
        : base(elements.Length)
    {
        Value = new PostScriptArrayValue(elements);
    }

    private protected PostScriptCollection(PostScriptCollection source)
        : base(source)
    {
        Value = source.Value;
    }

    /// <summary>
    /// Gets the elements.
    /// </summary>
    public Span<PostScriptToken> Elements => Value.Elements.AsSpan(Offset, Length);

    /// <inheritdoc />
    public override PostScriptValue SharedValue => Value;

    private protected PostScriptArrayValue Value { get; }

    /// <summary>
    /// Returns true only when <paramref name="other"/> is the same part of the same shared elements.
    /// An array and a procedure can be equal.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other is PostScriptCollection collection
            && ReferenceEquals(Value, collection.Value)
            && Offset == collection.Offset
            && Length == collection.Length;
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
        return Elements[GetIndex(keyOrIndex)];
    }

    /// <summary>
    /// Replaces the element at an index.
    /// </summary>
    /// <param name="keyOrIndex">The zero-based index, an integer.</param>
    /// <param name="value">The new element.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        Elements[GetIndex(keyOrIndex)] = value;
    }

    private protected override void CopyElements(PostScriptSequence source, int index)
    {
        if (source is not PostScriptCollection collection)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "object to copy into an array is not an array: " + source);
        }

        collection.Elements.CopyTo(Elements.Slice(index));
    }
}
