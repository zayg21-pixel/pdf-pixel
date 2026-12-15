using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;

namespace PdfPixel.Snap.Imaging;

/// <summary>
/// The grid an image source is sized to, in the source's own orientation, and how device pixels map onto it.
/// </summary>
internal readonly struct SnapImageGrid
{
    public SnapImageGrid(in PdfImageRowAxisMapping horizontal, in PdfImageRowAxisMapping vertical, in PdfMatrix deviceToGrid)
    {
        Horizontal = horizontal;
        Vertical = vertical;
        DeviceToGrid = deviceToGrid;
    }

    /// <summary>
    /// Gets how the grid's columns map onto the source's sample columns.
    /// </summary>
    public PdfImageRowAxisMapping Horizontal { get; }

    /// <summary>
    /// Gets how the grid's rows map onto the source's sample rows.
    /// </summary>
    public PdfImageRowAxisMapping Vertical { get; }

    /// <summary>
    /// Gets the matrix from device space to the grid, whose sample at column c and row r spans [c, c + 1) and
    /// [r, r + 1).
    /// </summary>
    public PdfMatrix DeviceToGrid { get; }
}
