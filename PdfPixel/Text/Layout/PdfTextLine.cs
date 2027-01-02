namespace PdfPixel.Text.Layout;

/// <summary>
/// One line of a <see cref="PdfTextLayout"/>, placed from the top-left corner of the layout, y down.
/// </summary>
public sealed class PdfTextLine
{
    internal PdfTextLine(
        int textStart,
        int textLength,
        int runStart,
        int runCount,
        int glyphCount,
        float baseline,
        float width,
        float indent,
        in PdfTextLineMetrics metrics,
        PdfTextParagraphStyle paragraphStyle)
    {
        TextStart = textStart;
        TextLength = textLength;
        RunStart = runStart;
        RunCount = runCount;
        GlyphCount = glyphCount;
        Top = baseline - metrics.Ascent;
        Baseline = baseline;
        Width = width;
        Indent = indent;
        Height = metrics.Height;
        ParagraphStyle = paragraphStyle;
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
    /// Gets the top of the line, the largest ascent of its fonts above the baseline.
    /// </summary>
    public float Top { get; }

    /// <summary>
    /// Gets the baseline of the line.
    /// </summary>
    public float Baseline { get; }

    /// <summary>
    /// Gets the width of the line.
    /// </summary>
    public float Width { get; }

    /// <summary>
    /// Gets the height of the line, from the largest ascent to the largest descent of its fonts.
    /// </summary>
    public float Height { get; }

    internal int RunStart { get; }

    internal int RunCount { get; }

    internal int GlyphCount { get; }

    internal PdfTextParagraphStyle ParagraphStyle { get; }

    /// <summary>
    /// The distance from the left margin to the area the line is aligned in.
    /// </summary>
    internal float Indent { get; }

    internal void Align(float layoutWidth)
    {
        float areaLeft = ParagraphStyle.LeftMargin + Indent;
        float areaWidth = layoutWidth - areaLeft - ParagraphStyle.RightMargin;

        Left = ParagraphStyle.Alignment switch
        {
            PdfTextAlignment.Centered => areaLeft + ((areaWidth - Width) / 2f),
            PdfTextAlignment.Right => areaLeft + areaWidth - Width,
            _ => areaLeft
        };
    }
}
