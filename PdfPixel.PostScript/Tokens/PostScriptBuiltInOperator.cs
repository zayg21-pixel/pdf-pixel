namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Built-in operator, the value of its name in systemdict.
/// </summary>
public sealed class PostScriptBuiltInOperator : PostScriptToken
{
    /// <summary>
    /// Initializes the operator with its name.
    /// </summary>
    /// <param name="name">Name of the operator.</param>
    public PostScriptBuiltInOperator(string name)
    {
        Name = new PostScriptName(name);
        IsExecutable = true;
    }

    /// <summary>
    /// Gets the name of the operator.
    /// </summary>
    public PostScriptName Name { get; }

    /// <summary>
    /// Returns true when <paramref name="other"/> is the same operator.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptBuiltInOperator builtIn && Name == builtIn.Name;

    /// <inheritdoc />
    public override int GetHashCode() => Name.GetHashCode();

    /// <summary>
    /// Returns the name of the operator as PostScript prints it, such as --add--.
    /// </summary>
    public override string ToString() => "--" + Name.Text + "--";
}
