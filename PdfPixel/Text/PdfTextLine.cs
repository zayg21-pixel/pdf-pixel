namespace PdfPixel.Text;

/// <summary>
/// One line of a <see cref="PdfTextLayout"/>, placed from the top-left corner of the layout, y down.
/// </summary>
public sealed class PdfTextLine
{
    internal PdfTextLine(int textStart, int textLength, int glyphStart, int glyphCount, float top, float width, float height)
    {
        TextStart = textStart;
        TextLength = textLength;
        GlyphStart = glyphStart;
        GlyphCount = glyphCount;
        Top = top;
        Width = width;
        Height = height;
    }

    /// <summary>
    /// Gets the index in the text the line starts at.
    /// </summary>
    public int TextStart { get; }

    /// <summary>
    /// Gets the length of the line in the text, without the space or the line break it ends at.
    /// </summary>
    public int TextLength { get; }

    /// <summary>
    /// Gets the left edge of the line, negative when it is wider than the area it is aligned in.
    /// </summary>
    public float Left { get; private set; }

    /// <summary>
    /// Gets the top of the line, the ascent of its font above the baseline.
    /// </summary>
    public float Top { get; }

    /// <summary>
    /// Gets the width of the line.
    /// </summary>
    public float Width { get; }

    /// <summary>
    /// Gets the height of the line, from the ascent to the descent of its font.
    /// </summary>
    public float Height { get; }

    internal int GlyphStart { get; }

    internal int GlyphCount { get; }

    internal void Align(PdfTextAlignment alignment, float layoutWidth)
    {
        Left = alignment switch
        {
            PdfTextAlignment.Centered => (layoutWidth - Width) / 2f,
            PdfTextAlignment.Right => layoutWidth - Width,
            _ => 0f
        };
    }
}
