using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Literal name token (source had leading '/'). Pushed as a data object.
/// </summary>
public sealed class PostScriptLiteralName : PostScriptToken
{
    /// <summary>
    /// Initializes the literal name token with the specified name.
    /// </summary>
    /// <param name="name">The name string as it appears after the leading '/' in PostScript source.</param>
    public PostScriptLiteralName(string name) => Name = name;

    /// <summary>
    /// Gets the name string. Literal names are pushed onto the stack as data objects rather than being executed.
    /// </summary>
    public string Name { get; }

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable) => isExecutable ? new PostScriptExecutableName(Name) : this;

    /// <summary>
    /// Returns a diagnostic string showing the literal name enclosed in quotes.
    /// </summary>
    public override string ToString() => "LiteralName: {\"" + Name + "\"}";

    /// <summary>
    /// Returns true when <paramref name="other"/> is a name or a string with the same characters.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other switch
        {
            PostScriptLiteralName literalName => string.Equals(Name, literalName.Name, StringComparison.Ordinal),
            PostScriptExecutableName executableName => string.Equals(Name, executableName.Name.Text, StringComparison.Ordinal),
            PostScriptString text => text.EqualsToken(this),
            _ => false
        };
    }

    /// <summary>
    /// Returns a hash code derived from the name string using ordinal comparison rules.
    /// </summary>
    public override int GetHashCode() => (Name == null) ? 0 : StringComparer.Ordinal.GetHashCode(Name);
}
