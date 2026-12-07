using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Rendering;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// A page of a <see cref="ContentUpdateRequest"/>.
/// </summary>
internal sealed class ContentUpdatePage
{
    /// <summary>
    /// Initializes the page of a request.
    /// </summary>
    public ContentUpdatePage(PdfPanelPage page, int rotation, PdfPageTileSettings settings, IReadOnlyList<PdfIntegerPoint> gridPoints)
    {
        Page = page;
        Rotation = rotation;
        Settings = settings;
        GridPoints = gridPoints;
    }

    /// <summary>
    /// The page.
    /// </summary>
    public PdfPanelPage Page { get; }

    /// <summary>
    /// Rotation of the page in degrees when the request was built.
    /// </summary>
    public int Rotation { get; }

    /// <summary>
    /// Settings the tiles of the page are rasterized with; without annotation states when the page's annotations were not
    /// loaded when the request was built.
    /// </summary>
    public PdfPageTileSettings Settings { get; }

    /// <summary>
    /// Columns and rows of the tiles of the page to rasterize, on the tile grid of the request's scale and tile size,
    /// in the order they are rasterized.
    /// </summary>
    public IReadOnlyList<PdfIntegerPoint> GridPoints { get; }
}
