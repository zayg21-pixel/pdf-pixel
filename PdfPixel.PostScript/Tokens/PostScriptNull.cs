namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Null object, the initial value of the elements of a new array.
/// </summary>
public sealed class PostScriptNull : PostScriptToken
{
    /// <summary>
    /// Gets the literal null object.
    /// </summary>
    public static readonly PostScriptNull Instance = new();

    private PostScriptNull()
    {
    }

    /// <summary>
    /// Returns true when <paramref name="other"/> is a null object.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptNull;

    /// <inheritdoc />
    public override int GetHashCode() => typeof(PostScriptNull).GetHashCode();

    /// <inheritdoc />
    public override string ToString() => "Null";
}
