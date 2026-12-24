using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class of the composite objects with elements at consecutive indices: arrays, procedures and strings.
/// </summary>
public abstract class PostScriptSequence : PostScriptComposite
{
    private protected PostScriptSequence(int length) => Length = length;

    /// <summary>
    /// Initializes a part of another object, with the same access.
    /// </summary>
    private protected PostScriptSequence(PostScriptSequence source, int index, int count)
    {
        Offset = source.Offset + index;
        Length = count;
        AccessLevel = source.AccessLevel;
    }

    /// <summary>
    /// Gets the number of elements.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets the index of the first element in the shared value.
    /// </summary>
    private protected int Offset { get; }

    private protected bool IsReadable => AccessLevel <= PostScriptAccess.ReadOnly;

    /// <summary>
    /// Returns a part of this object. Throws when the part is out of range.
    /// </summary>
    /// <param name="index">The index of the first element of the part.</param>
    /// <param name="count">The number of elements of the part.</param>
    /// <returns>The part, sharing its elements with this object.</returns>
    public PostScriptSequence GetInterval(int index, int count)
    {
        EnsureAccess(PostScriptAccessOperation.Read);
        EnsureInterval(index, count);

        return CreateInterval(index, count);
    }

    /// <summary>
    /// Replaces a part of this object by all elements of another one. Throws when they do not fit.
    /// </summary>
    /// <param name="index">The index of the first element to replace.</param>
    /// <param name="source">The object to copy, a string for a string, otherwise an array or a procedure.</param>
    public void PutInterval(int index, PostScriptSequence source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        EnsureAccess(PostScriptAccessOperation.Modify);
        source.EnsureAccess(PostScriptAccessOperation.Read);
        EnsureInterval(index, source.Length);

        CopyElements(source, index);
    }

    /// <summary>
    /// Replaces the first elements by those of another object. Throws when this object is shorter.
    /// </summary>
    /// <param name="source">The object to copy, a string for a string, otherwise an array or a procedure.</param>
    /// <returns>The replaced part, sharing its elements with this object.</returns>
    public PostScriptSequence CopyFrom(PostScriptSequence source)
    {
        PutInterval(0, source);
        return GetInterval(0, source.Length);
    }

    private protected abstract PostScriptSequence CreateInterval(int index, int count);

    /// <summary>
    /// Copies elements that fit. Throws when the elements of the source are of another kind.
    /// </summary>
    private protected abstract void CopyElements(PostScriptSequence source, int index);

    /// <summary>
    /// Returns the index an operand stands for. Throws when it is not an integer or is out of range.
    /// </summary>
    private protected int GetIndex(PostScriptToken token)
    {
        if (token is not PostScriptInteger integer)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "index is not an integer: " + token);
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= Length)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "index out of range: " + token);
        }

        return index;
    }

    // An empty part can start at the end.
    private void EnsureInterval(int index, int count)
    {
        if (index < 0 || index > Length || count < 0 || count > Length - index)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "interval out of range: index " + index + ", count " + count + ", length " + Length);
        }
    }
}
