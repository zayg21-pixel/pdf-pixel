namespace PdfPixel.Text.Layout;

/// <summary>
/// A place in a line a tab advances to.
/// </summary>
internal readonly struct PdfTextTabStop
{
    public PdfTextTabStop(float position, PdfTextTabAlignment alignment)
    {
        Position = position;
        Alignment = alignment;
    }

    /// <summary>
    /// The distance from the left margin of the paragraph.
    /// </summary>
    public float Position { get; }

    public PdfTextTabAlignment Alignment { get; }
}
