using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// File object standing for the program that is evaluated.
/// </summary>
public sealed class PostScriptFile : PostScriptToken
{
    /// <inheritdoc />
    public override bool EqualsToken(PostScriptToken other) => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    public override string ToString() => "File";
}
