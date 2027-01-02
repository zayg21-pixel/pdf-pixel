namespace PdfPixel.Text.Layout;

/// <summary>
/// How the font size of a <see cref="PdfTextLayout"/> is fitted to its maximum width and height.
/// </summary>
public enum PdfTextFontSizeFit
{
    /// <summary>
    /// The given size is kept.
    /// </summary>
    None,

    /// <summary>
    /// The given size is reduced until the text fits.
    /// </summary>
    Shrink,

    /// <summary>
    /// The largest size the text fits at is used.
    /// </summary>
    Fill
}
