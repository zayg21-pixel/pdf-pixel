using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Paints the pixels of one row of a draw, given how much the draw covers each pixel.
/// </summary>
internal interface ISnapRowPainter
{
    /// <summary>
    /// Paints the runs of <paramref name="row"/>, covered as it says.
    /// </summary>
    void PaintRow(in SnapCoverageRow row);
}
