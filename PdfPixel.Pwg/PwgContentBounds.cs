namespace PdfPixel.Pwg;

/// <summary>
/// The pixels of a PWG Raster page that hold content, as the file stores them.
/// </summary>
public readonly struct PwgContentBounds
{
    /// <summary>
    /// Initializes the bounds.
    /// </summary>
    /// <param name="left">Left edge.</param>
    /// <param name="top">Top edge.</param>
    /// <param name="right">Right edge.</param>
    /// <param name="bottom">Bottom edge.</param>
    public PwgContentBounds(int left, int top, int right, int bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>
    /// Left edge.
    /// </summary>
    public int Left { get; }

    /// <summary>
    /// Top edge.
    /// </summary>
    public int Top { get; }

    /// <summary>
    /// Right edge.
    /// </summary>
    public int Right { get; }

    /// <summary>
    /// Bottom edge.
    /// </summary>
    public int Bottom { get; }
}
