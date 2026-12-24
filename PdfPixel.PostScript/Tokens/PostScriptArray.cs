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
        : this(new PostScriptArrayValue(elements ?? throw new ArgumentNullException(nameof(elements))), elements.Length)
    {
    }

    private PostScriptArray(PostScriptArrayValue value, int length)
        : base(value, length)
    {
    }

    /// <summary>
    /// Returns a diagnostic string showing the number of elements in the array.
    /// </summary>
    public override string ToString() => "Array(count=" + Elements.Length + ")";

    /// <summary>
    /// Creates the executable form of this array.
    /// </summary>
    /// <returns>A procedure sharing its tokens with this array.</returns>
    public PostScriptProcedure ToProcedure()
    {
        PostScriptProcedure procedure = new(Value, Elements.Length);
        procedure.SetAccessLevel(AccessLevel);

        return procedure;
    }

    /// <summary>
    /// Replaces the first elements by those of another collection. Throws when this array is shorter.
    /// </summary>
    /// <param name="source">The collection to copy.</param>
    /// <returns>The replaced part, sharing its elements with this array.</returns>
    public PostScriptArray CopyFrom(PostScriptCollection source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        EnsureAccess(PostScriptAccessOperation.Modify);

        if (source.Elements.Length > Elements.Length)
        {
            throw new InvalidOperationException("rangecheck: array to copy into is too short");
        }

        source.Elements.CopyTo(Elements);
        return new PostScriptArray(Value, source.Elements.Length);
    }
}
