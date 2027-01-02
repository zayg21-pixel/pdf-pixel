namespace PdfPixel.Text.Layout;

/// <summary>
/// A part of a text laid out as one paragraph. It can have line breaks, and includes the one before the next paragraph.
/// </summary>
internal readonly struct PdfTextParagraph
{
    public PdfTextParagraph(int textLength, PdfTextParagraphStyle style)
    {
        TextLength = textLength;
        Style = style;
    }

    public int TextLength { get; }

    public PdfTextParagraphStyle Style { get; }
}
