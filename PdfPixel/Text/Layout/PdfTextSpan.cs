namespace PdfPixel.Text.Layout;

/// <summary>
/// A part of a text in one style.
/// </summary>
internal readonly struct PdfTextSpan
{
    public PdfTextSpan(string text, PdfTextStyle style)
    {
        Text = text;
        Style = style;
    }

    public string Text { get; }

    public PdfTextStyle Style { get; }
}
