namespace PdfPixel.Text.RichText;

/// <summary>
/// The styles that apply inside an element, with those inherited from the elements around it.
/// </summary>
internal sealed class PdfRichTextElementState
{
    public PdfRichTextElementState(PdfRichTextStyle style, PdfRichTextParagraphStyle paragraphStyle)
    {
        Style = style;
        ParagraphStyle = paragraphStyle;
    }

    public PdfRichTextStyle Style { get; }

    public PdfRichTextParagraphStyle ParagraphStyle { get; }

    /// <summary>
    /// The number of tabs the element stands for. It is not inherited.
    /// </summary>
    public int TabCount { get; set; }
}
