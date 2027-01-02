namespace PdfPixel.Text.Layout;

/// <summary>
/// The glyphs of one style next to each other in a <see cref="PdfTextLine"/>, placed from the start of the run in units of
/// its font size.
/// </summary>
internal readonly struct PdfTextRun
{
    public PdfTextRun(PdfTextStyle style, float fontSize, float horizontalScale, float rise, float left, int glyphStart, int glyphCount)
    {
        Style = style;
        FontSize = fontSize;
        HorizontalScale = horizontalScale;
        Rise = rise;
        Left = left;
        GlyphStart = glyphStart;
        GlyphCount = glyphCount;
    }

    public PdfTextStyle Style { get; }

    /// <summary>
    /// The size the font was fitted to.
    /// </summary>
    public float FontSize { get; }

    /// <summary>
    /// The factor from the units of the glyphs to those of the layout.
    /// </summary>
    public float HorizontalScale { get; }

    /// <summary>
    /// The rise at <see cref="FontSize"/>.
    /// </summary>
    public float Rise { get; }

    /// <summary>
    /// The distance from the left edge of the line.
    /// </summary>
    public float Left { get; }

    public int GlyphStart { get; }

    public int GlyphCount { get; }
}
