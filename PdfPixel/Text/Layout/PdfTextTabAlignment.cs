namespace PdfPixel.Text.Layout;

/// <summary>
/// Which place of the text after a tab, up to the next tab or the end of the line, is put at the tab stop.
/// </summary>
internal enum PdfTextTabAlignment
{
    Left,

    Centered,

    Right,

    /// <summary>
    /// The first decimal separator, or the right edge when there is none.
    /// </summary>
    Decimal
}
