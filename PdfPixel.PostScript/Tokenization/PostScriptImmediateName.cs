using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// A name after two slashes in program text. The program never sees it: its value takes its place
/// when the program reaches the object it is in.
/// </summary>
internal sealed class PostScriptImmediateName : PostScriptToken
{
    public PostScriptImmediateName(string name) => Name = new PostScriptExecutableName(name);

    public PostScriptExecutableName Name { get; }

    /// <inheritdoc />
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptImmediateName immediateName && Name.EqualsToken(immediateName.Name);

    /// <inheritdoc />
    public override int GetHashCode() => Name.GetHashCode();

    /// <inheritdoc />
    public override string ToString() => "ImmediateName: " + Name.Name.Text;
}
