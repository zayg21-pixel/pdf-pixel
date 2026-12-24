using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// PostScript array object (literal [ ... ] or created via 'array').
/// </summary>
public sealed class PostScriptArray : PostScriptCollection
{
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
        : base(elements ?? throw new ArgumentNullException(nameof(elements)))
    {
    }

    internal PostScriptArray(PostScriptCollection source, int index, int count, bool isPacked)
        : base(source, index, count, isPacked)
    {
    }

    /// <summary>
    /// Returns a diagnostic string showing the number of elements in the array.
    /// </summary>
    public override string ToString() => "Array(count=" + Length + ")";

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable)
        => isExecutable ? new PostScriptProcedure(this, 0, Length, IsPacked) : this;

    private protected override PostScriptCollection CreatePart(int index, int count, bool isPacked)
        => new PostScriptArray(this, index, count, isPacked);
}
