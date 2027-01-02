namespace PdfPixel.Text.Layout;

/// <summary>
/// The shaped characters between two line breaks, a whole paragraph or a part of one.
/// </summary>
internal sealed class PdfTextSegment
{
    public PdfTextSegment(
        PdfTextLayoutCharacter[] characters,
        PdfTextStyle style,
        PdfTextParagraphStyle paragraphStyle,
        bool isParagraphStart,
        bool isParagraphEnd)
    {
        Characters = characters;
        Style = style;
        ParagraphStyle = paragraphStyle;
        IsParagraphStart = isParagraphStart;
        IsParagraphEnd = isParagraphEnd;
    }

    public PdfTextLayoutCharacter[] Characters { get; }

    /// <summary>
    /// The style at the start of the segment, which gives a line without characters its height.
    /// </summary>
    public PdfTextStyle Style { get; }

    public PdfTextParagraphStyle ParagraphStyle { get; }

    public bool IsParagraphStart { get; }

    public bool IsParagraphEnd { get; }

    public float Indent => IsParagraphStart ? ParagraphStyle.FirstLineIndent : 0f;
}
