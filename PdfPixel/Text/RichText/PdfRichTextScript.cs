namespace PdfPixel.Text.RichText;

/// <summary>
/// Whether a text is set smaller and off the baseline.
/// </summary>
public enum PdfRichTextScript
{
    /// <summary>
    /// On the baseline, at the full font size.
    /// </summary>
    None,

    /// <summary>
    /// Below the baseline.
    /// </summary>
    Subscript,

    /// <summary>
    /// Above the baseline.
    /// </summary>
    Superscript
}
