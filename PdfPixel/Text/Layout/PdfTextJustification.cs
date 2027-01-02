namespace PdfPixel.Text.Layout;

/// <summary>
/// Which lines of a paragraph are stretched to its whole width by widening their spaces.
/// </summary>
internal enum PdfTextJustification
{
    None,

    AllButLastLine,

    AllLines
}
