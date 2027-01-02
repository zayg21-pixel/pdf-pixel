using System;

namespace PdfPixel.Text.RichText;

/// <summary>
/// A paragraph of a <see cref="PdfRichText"/>.
/// </summary>
public readonly struct PdfRichTextParagraph
{
    internal PdfRichTextParagraph(int textLength, PdfRichTextParagraphStyle style)
    {
        TextLength = textLength;
        Style = style ?? throw new ArgumentNullException(nameof(style));
    }

    /// <summary>
    /// Gets how many places of the text the paragraph takes, with the line break before the next paragraph.
    /// </summary>
    public int TextLength { get; }

    /// <summary>
    /// Gets the style of the paragraph.
    /// </summary>
    public PdfRichTextParagraphStyle Style { get; }
}
