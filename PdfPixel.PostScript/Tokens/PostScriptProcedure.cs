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
        : this(new PostScriptArrayValue(tokens ?? throw new ArgumentNullException(nameof(tokens))), tokens.Length)
    {
    }

    internal PostScriptProcedure(PostScriptArrayValue value, int length)
        : base(value, length)
    {
        IsExecutable = true;
    }

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable)
        => isExecutable ? this : new PostScriptArray(Value, Elements.Length).WithAccess(AccessLevel);

    /// <summary>
    /// Returns a diagnostic string showing the token count and current access level.
    /// </summary>
    public override string ToString() => "Procedure(count=" + Elements.Length + ", access=" + AccessLevel + ")";
}
