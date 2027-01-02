namespace PdfPixel.Text.Layout;

/// <summary>
/// How the spaces of a justified line are widened.
/// </summary>
internal readonly struct PdfTextLineStretch
{
    public PdfTextLineStretch(int start, int end, float spaceWidth)
    {
        Start = start;
        End = end;
        SpaceWidth = spaceWidth;
    }

    /// <summary>
    /// The index in the line of the first character whose space is widened.
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// The index in the line of the spaces at its end, which take no width.
    /// </summary>
    public int End { get; }

    /// <summary>
    /// The width added to each space.
    /// </summary>
    public float SpaceWidth { get; }
}
