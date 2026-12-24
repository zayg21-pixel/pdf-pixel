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

    internal PostScriptProcedure(PostScriptArray array)
        : base(array)
    {
        IsExecutable = true;
    }

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable) => isExecutable ? this : new PostScriptArray(this);

    /// <summary>
    /// Returns a diagnostic string showing the token count and current access level.
    /// </summary>
    public override string ToString() => "Procedure(count=" + Length + ", access=" + AccessLevel + ")";
}
