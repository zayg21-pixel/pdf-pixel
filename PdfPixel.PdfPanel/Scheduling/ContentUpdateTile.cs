using PdfPixel.Geometry;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// A tile of a <see cref="ContentUpdatePage"/>.
/// </summary>
internal sealed class ContentUpdateTile
{
    /// <summary>
    /// Initializes the tile of a request.
    /// </summary>
    public ContentUpdateTile(in PdfIntegerPoint gridPoint, IPdfCancellableExecutionObserver observer)
    {
        GridPoint = gridPoint;
        Observer = observer;
    }

    /// <summary>
    /// Column and row of the tile on the tile grid of the request's scale and tile size.
    /// </summary>
    public PdfIntegerPoint GridPoint { get; }

    /// <summary>
    /// Observer the tile is rasterized with, cancelled when the tile is no longer needed.
    /// </summary>
    public IPdfCancellableExecutionObserver Observer { get; }
}
