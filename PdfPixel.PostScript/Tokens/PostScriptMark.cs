namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Sentinel token representing a PostScript stack mark (produced by 'mark').
/// Used by cleartomark and counttomark operators.
/// </summary>
public sealed class PostScriptMark : PostScriptToken
{
    /// <summary>
    /// Gets the literal mark.
    /// </summary>
    public static readonly PostScriptMark Instance = new();

    private PostScriptMark()
    {
    }

    /// <summary>
    /// Returns true when <paramref name="other"/> is a mark.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptMark;

    /// <inheritdoc />
    public override int GetHashCode() => typeof(PostScriptMark).GetHashCode();

    /// <summary>
    /// Returns the diagnostic string "Mark".
    /// </summary>
    public override string ToString() => "Mark";
}
