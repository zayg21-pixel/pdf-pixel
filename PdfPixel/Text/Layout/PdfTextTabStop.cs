namespace PdfPixel.Text.Layout;

/// <summary>
/// A place in a line a tab advances to.
/// </summary>
public readonly struct PdfTextTabStop
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfTextTabStop"/> struct.
    /// </summary>
    /// <param name="position">The distance from the left margin of the paragraph.</param>
    /// <param name="alignment">The place of the text put at the tab stop.</param>
    public PdfTextTabStop(float position, PdfTextTabAlignment alignment)
    {
        Position = position;
        Alignment = alignment;
    }

    /// <summary>
    /// Gets the distance from the left margin of the paragraph.
    /// </summary>
    public float Position { get; }

    /// <summary>
    /// Gets the place of the text put at the tab stop.
    /// </summary>
    public PdfTextTabAlignment Alignment { get; }
}
