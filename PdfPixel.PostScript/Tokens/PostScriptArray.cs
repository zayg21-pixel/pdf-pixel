using System.Runtime.CompilerServices;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// PostScript array object (literal [ ... ] or created via 'array').
/// </summary>
public sealed class PostScriptArray : PostScriptComposite, IPostScriptCollection
{
    private readonly PostScriptArrayValue _value;
    private readonly int _length;

    /// <summary>
    /// Initializes an array with the specified capacity. All elements are initially the null object.
    /// </summary>
    /// <param name="capacity">The fixed length of the array.</param>
    public PostScriptArray(int capacity)
        : this(new PostScriptToken[capacity])
    {
        Elements.Fill(PostScriptNull.Instance);
    }

    /// <summary>
    /// Initializes an array wrapping the supplied element sequence directly.
    /// </summary>
    /// <param name="elements">The token elements to store in this array.</param>
    public PostScriptArray(PostScriptToken[] elements)
    {
        if (elements == null)
        {
            throw new ArgumentNullException(nameof(elements));
        }

        _value = new PostScriptArrayValue(elements);
        _length = elements.Length;
        Items = elements;
    }

    private PostScriptArray(PostScriptArrayValue value, int length)
    {
        _value = value;
        _length = length;
        Items = new ArraySegment<PostScriptToken>(value.Elements, 0, length);
    }

    /// <summary>
    /// Gets the elements held by this PostScript array object.
    /// </summary>
    public Span<PostScriptToken> Elements => _value.Elements.AsSpan(0, _length);

    /// <summary>
    /// Gets the elements as a read-only list, satisfying <see cref="IPostScriptCollection"/>.
    /// </summary>
    public IReadOnlyList<PostScriptToken> Items { get; }

    /// <inheritdoc />
    public override PostScriptValue SharedValue => _value;

    /// <summary>
    /// Returns a diagnostic string showing the number of elements in the array.
    /// </summary>
    public override string ToString() => "Array(count=" + _length + ")";

    /// <summary>
    /// Returns true only when <paramref name="other"/> is an array of the same length sharing the elements of this one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other is PostScriptArray array
            && ReferenceEquals(_value, array._value)
            && _length == array._length;
    }

    /// <summary>
    /// Returns a hash code based on the identity of the elements.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(_value);

    /// <summary>
    /// Creates the executable form of this array.
    /// </summary>
    /// <returns>A procedure sharing its tokens with this array.</returns>
    public PostScriptProcedure ToProcedure()
    {
        PostScriptProcedure procedure = new(_value, _length);
        procedure.SetAccessLevel(AccessLevel);

        return procedure;
    }

    /// <summary>
    /// Replaces the first elements by those of another collection. Throws when this array is shorter.
    /// </summary>
    /// <param name="source">The collection to copy.</param>
    /// <returns>The replaced part, sharing its elements with this array.</returns>
    public PostScriptArray CopyFrom(IPostScriptCollection source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        EnsureAccess(PostScriptAccessOperation.Modify);

        IReadOnlyList<PostScriptToken> items = source.Items;
        if (items.Count > _length)
        {
            throw new InvalidOperationException("rangecheck: array to copy into is too short");
        }

        for (int i = 0; i < items.Count; i++)
        {
            _value.Elements[i] = items[i];
        }

        return new PostScriptArray(_value, items.Count);
    }

    /// <summary>
    /// Retrieve element at numeric index.
    /// </summary>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);
        if (keyOrIndex is not PostScriptInteger integer)
        {
            throw new InvalidOperationException("typecheck: array index must be integer");
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= Elements.Length)
        {
            throw new InvalidOperationException("rangecheck: array index out of range");
        }

        return Elements[index];
    }

    /// <summary>
    /// Set element at numeric index.
    /// </summary>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        if (keyOrIndex is not PostScriptInteger integer)
        {
            throw new InvalidOperationException("typecheck: array index must be integer");
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= Elements.Length)
        {
            throw new InvalidOperationException("rangecheck: array index out of range");
        }

        Elements[index] = value;
    }
}
