namespace PdfPixel.Text.Layout;

/// <summary>
/// Which lines of a paragraph are stretched to its whole width by widening their spaces.
/// </summary>
public enum PdfTextJustification
{
    /// <summary>
    /// No lines.
    /// </summary>
    None,

    /// <summary>
    /// All lines except the last one.
    /// </summary>
    AllButLastLine,

    /// <summary>
    /// All lines.
    /// </summary>
    AllLines
}
