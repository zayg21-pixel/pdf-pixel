using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Procedure ( { ... } ): an executable array.
/// </summary>
public sealed class PostScriptProcedure : PostScriptCollection
{
    /// <summary>
    /// Initializes the procedure with the tokens of its body.
    /// </summary>
    /// <param name="tokens">The tokens in their order, not copied.</param>
    public PostScriptProcedure(PostScriptToken[] tokens)
        : base(tokens ?? throw new ArgumentNullException(nameof(tokens)))
    {
        IsExecutable = true;
    }

    internal PostScriptProcedure(PostScriptCollection source, int index, int count, bool isPacked)
        : base(source, index, count, isPacked)
    {
        IsExecutable = true;
    }

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable)
        => isExecutable ? this : new PostScriptArray(this, 0, Length, IsPacked);

    /// <summary>
    /// Returns a diagnostic string showing the token count and current access level.
    /// </summary>
    public override string ToString() => "Procedure(count=" + Length + ", access=" + AccessLevel + ")";

    private protected override PostScriptCollection CreatePart(int index, int count, bool isPacked)
        => new PostScriptProcedure(this, index, count, isPacked);
}
