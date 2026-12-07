namespace PdfPixel.Snap.Painting;

/// <summary>
/// Paints the pixels of one run of a draw, given how much the draw covers each pixel.
/// </summary>
internal interface ISnapRowPainter
{
    /// <summary>
    /// Paints <paramref name="count"/> pixels of row <paramref name="y"/> from column <paramref name="left"/>, covered as
    /// <paramref name="coverage"/> says.
    /// </summary>
    void PaintRow(int y, int left, int count, in SnapRowValues coverage);
}
