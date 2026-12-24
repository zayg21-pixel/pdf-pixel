using PdfPixel.PostScript.Tokenization;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Real number token.
/// </summary>
public sealed class PostScriptReal : PostScriptNumber
{
    /// <summary>
    /// Initializes the real token with the specified value.
    /// </summary>
    /// <param name="value">The value to represent.</param>
    public PostScriptReal(float value) => Number = value;

    /// <inheritdoc />
    public override float Number { get; }

    /// <inheritdoc />
    public override string ToString() => PostScriptNumberFormatter.Format(this);
}
