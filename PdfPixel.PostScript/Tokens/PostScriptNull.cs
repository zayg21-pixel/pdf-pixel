using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Null object, the initial value of the elements of a new array.
/// </summary>
public sealed class PostScriptNull : PostScriptToken
{
    /// <summary>
    /// Gets the only null object.
    /// </summary>
    public static readonly PostScriptNull Instance = new();

    private PostScriptNull()
    {
    }

    /// <inheritdoc />
    public override bool EqualsToken(PostScriptToken other) => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    public override string ToString() => "Null";
}
