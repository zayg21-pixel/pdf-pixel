namespace PdfPixel.Text.Layout;

/// <summary>
/// Which place of the text after a tab, up to the next tab or the end of the line, is put at the tab stop.
/// </summary>
public enum PdfTextTabAlignment
{
    /// <summary>
    /// The left edge.
    /// </summary>
    Left,

    /// <summary>
    /// The center.
    /// </summary>
    Centered,

    /// <summary>
    /// The right edge.
    /// </summary>
    Right,

    /// <summary>
    /// The first decimal separator, or the right edge when there is none.
    /// </summary>
    Decimal
}
