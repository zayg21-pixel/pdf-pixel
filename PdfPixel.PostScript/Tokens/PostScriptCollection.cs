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

    /// <summary>
    /// Initializes a part of another object, sharing its elements. A packed array is at least read-only.
    /// </summary>
    private protected PostScriptCollection(PostScriptCollection source, int index, int count, bool isPacked)
        : base(source, index, count)
    {
        Value = source.Value;
        IsPacked = isPacked;

        if (isPacked && AccessLevel < PostScriptAccess.ReadOnly)
        {
            AccessLevel = PostScriptAccess.ReadOnly;
        }
    }

    /// <summary>
    /// Gets whether this is a packed array, which cannot be modified.
    /// </summary>
    public bool IsPacked { get; }

    /// <summary>
    /// Gets the elements.
    /// </summary>
    public Span<PostScriptToken> Elements => Value.Elements.AsSpan(Offset, Length);

    /// <inheritdoc />
    public override PostScriptValue SharedValue => Value;

    private protected PostScriptArrayValue Value { get; }

    /// <summary>
    /// Returns this object as a packed array. The objects in it are left as they are.
    /// </summary>
    /// <returns>The packed array, sharing its elements with this object.</returns>
    public PostScriptCollection ToPacked() => CreatePart(0, Length, isPacked: true);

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
        int index = GetIndex(keyOrIndex);
        EnsureCanHold(value);

        Elements[index] = value;
    }

    /// <summary>
    /// Replaces the first elements.
    /// </summary>
    /// <param name="elements">The new elements, not more than there are.</param>
    public void SetElements(in ReadOnlySpan<PostScriptToken> elements)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        StoreElements(elements, 0);
    }

    private protected abstract PostScriptCollection CreatePart(int index, int count, bool isPacked);

    private protected override PostScriptSequence CreateInterval(int index, int count) => CreatePart(index, count, IsPacked);

    private protected override void CopyElements(PostScriptSequence source, int index)
    {
        if (source is not PostScriptCollection collection)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "object to copy into an array is not an array: " + source);
        }

        StoreElements(collection.Elements, index);
    }

    private void StoreElements(in ReadOnlySpan<PostScriptToken> elements, int index)
    {
        foreach (PostScriptToken element in elements)
        {
            EnsureCanHold(element);
        }

        elements.CopyTo(Elements.Slice(index));
    }
}
