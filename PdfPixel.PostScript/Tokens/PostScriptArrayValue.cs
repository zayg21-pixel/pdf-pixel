using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Elements of an array or a procedure.
/// </summary>
public sealed class PostScriptArrayValue : PostScriptValue
{
    /// <summary>
    /// Initializes the value with its elements.
    /// </summary>
    /// <param name="elements">The elements, not copied.</param>
    public PostScriptArrayValue(PostScriptToken[] elements) => Elements = elements;

    /// <summary>
    /// Gets the elements.
    /// </summary>
    public PostScriptToken[] Elements { get; }

    /// <inheritdoc />
    public override IEnumerable<PostScriptToken> Children => Elements;

    /// <inheritdoc />
    public override PostScriptValue Clone() => new PostScriptArrayValue((PostScriptToken[])Elements.Clone());

    /// <inheritdoc />
    public override void Restore(PostScriptValue saved)
    {
        var value = (PostScriptArrayValue)saved;
        value.Elements.CopyTo(Elements, 0);
    }
}
