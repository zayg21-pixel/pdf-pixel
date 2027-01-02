using PdfPixel.Color.Paint;
using PdfPixel.Fonts;

namespace PdfPixel.Text.Layout;

/// <summary>
/// The font, size, paint, rise and lines of a part of a text.
/// </summary>
internal sealed class PdfTextStyle
{
    public PdfTextStyle(
        PdfNamedFont font,
        float fontSize,
        PdfPaint? paint = null,
        float rise = 0f,
        PdfTextDecoration decoration = PdfTextDecoration.None)
    {
        Font = font;
        FontSize = fontSize;
        Paint = paint;
        Rise = rise;
        Decoration = decoration;
    }

    public PdfNamedFont Font { get; }

    public float FontSize { get; }

    /// <summary>
    /// The paint, or <see langword="null"/> for the one the whole text is drawn with.
    /// </summary>
    public PdfPaint? Paint { get; }

    /// <summary>
    /// The distance from the baseline of the line up to the one of this part, at <see cref="FontSize"/>.
    /// </summary>
    public float Rise { get; }

    public PdfTextDecoration Decoration { get; }

    public PdfFontMetrics Metrics => Font.Shaper.Metrics;
}
