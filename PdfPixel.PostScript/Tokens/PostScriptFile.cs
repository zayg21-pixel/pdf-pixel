namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// File object standing for the program that is evaluated.
/// </summary>
public sealed class PostScriptFile : PostScriptToken
{
    /// <summary>
    /// Returns true when <paramref name="other"/> is a file, as there is only one.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptFile;

    /// <inheritdoc />
    public override int GetHashCode() => typeof(PostScriptFile).GetHashCode();

    /// <inheritdoc />
    public override string ToString() => "File";
}
