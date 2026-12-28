namespace PdfPixel.Text;

/// <summary>
/// One line of a <see cref="PdfTextLayout"/>, as a position in its glyphs.
/// </summary>
internal sealed class PdfTextLine
{
    public PdfTextLine(int glyphStart, int glyphCount, float width)
    {
        GlyphStart = glyphStart;
        GlyphCount = glyphCount;
        Width = width;
    }

    public int GlyphStart { get; }

    public int GlyphCount { get; }

    public float Width { get; }

    /// <summary>
    /// The start of the line from the left edge of the layout.
    /// </summary>
    public float Left { get; private set; }

    public void Align(PdfTextAlignment alignment, float layoutWidth)
    {
        Left = alignment switch
        {
            PdfTextAlignment.Centered => (layoutWidth - Width) / 2f,
            PdfTextAlignment.Right => layoutWidth - Width,
            _ => 0f
        };
    }
}
