using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Executable name token (bare name without leading slash). Subject to dictionary / builtin lookup.
/// </summary>
public sealed class PostScriptExecutableName : PostScriptToken
{
    /// <summary>
    /// Initializes the executable name token with the specified name.
    /// </summary>
    /// <param name="name">The bare name string as it appears in the PostScript source.</param>
    public PostScriptExecutableName(string name)
    {
        Name = new PostScriptName(name);
        IsExecutable = true;
    }

    /// <summary>
    /// Initializes the executable name token with the name of a built-in operator.
    /// </summary>
    /// <param name="operation">The operator, not <see cref="PostScriptOperator.Unknown"/>.</param>
    public PostScriptExecutableName(PostScriptOperator operation)
    {
        Name = new PostScriptName(operation);
        IsExecutable = true;
    }

    /// <summary>
    /// Gets the bare name that will be looked up in the dictionary stack or dispatched as a builtin operator.
    /// </summary>
    public PostScriptName Name { get; }

    /// <inheritdoc />
    public override PostScriptToken WithExecutable(bool isExecutable) => isExecutable ? this : new PostScriptLiteralName(Name.Text);

    /// <summary>
    /// Returns true when <paramref name="other"/> is a name or a string with the same characters.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other switch
        {
            PostScriptExecutableName executableName => Name.Equals(executableName.Name),
            PostScriptLiteralName or PostScriptString => other.EqualsToken(this),
            _ => false
        };
    }

    /// <summary>
    /// Returns a hash code of the characters, the same as that of an equal literal name or string.
    /// </summary>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name.Text);

    /// <inheritdoc />
    public override string ToString() => Name.Text;
}
