using PdfPixel.Geometry;
using PdfPixel.Memory;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// One tile of a page on the tile grid of a scale and tile size, covering at least the part of its grid cell on the
/// page (<see cref="PdfPageContentTiler.GetTilePixels"/>): its rasterized content, the host's target the content is shown on with the page's overlay drawn over it, both of the
/// tile's own size, and the settings it was rasterized with, empty until it is rasterized.
/// </summary>
internal sealed class PdfPageTile
{
    /// <summary>
    /// Initializes an empty tile at <paramref name="gridPoint"/> of the tile grid of <paramref name="scale"/> and
    /// <paramref name="tileSize"/>, covering <paramref name="pixels"/> of the page.
    /// </summary>
    public PdfPageTile(float scale, int tileSize, in PdfIntegerPoint gridPoint, in PdfIntegerRectangle pixels)
    {
        Scale = scale;
        TileSize = tileSize;
        GridPoint = gridPoint;
        Pixels = pixels;
        Destination = PdfPageContentTiler.GetContentRectangle(pixels, scale);
    }

    /// <summary>
    /// Gets the scale the tile is rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Gets the edge length of the cells of the tile's grid in device pixels.
    /// </summary>
    public int TileSize { get; }

    /// <summary>
    /// Gets the column and row of the tile on its grid.
    /// </summary>
    public PdfIntegerPoint GridPoint { get; }

    /// <summary>
    /// Gets the device pixels of the page the tile covers, its content and target the same size.
    /// </summary>
    public PdfIntegerRectangle Pixels { get; }

    /// <summary>
    /// Gets the part of the page the tile covers, in content coordinates.
    /// </summary>
    public PdfRectangle Destination { get; }

    /// <summary>
    /// Gets whether the tile was rasterized.
    /// </summary>
    public bool IsRasterized => Target != null;

    /// <summary>
    /// Gets the host's target the tile is shown on, or <see langword="null"/> while it is empty.
    /// </summary>
    public IPdfPanelRasterTarget? Target { get; private set; }

    /// <summary>
    /// Gets the rasterized pixels of the tile, without the overlay, in the layout of <see cref="Target"/>, or
    /// <see langword="null"/> while it is empty.
    /// </summary>
    public PdfMemoryBlock? Content { get; private set; }

    /// <summary>
    /// Gets the settings the tile was rasterized with, or <see langword="null"/> while it is empty.
    /// </summary>
    public PdfPageTileSettings? Settings { get; private set; }

    /// <summary>
    /// Gets whether a content update request built since the tile was created or last rasterized asks for it.
    /// </summary>
    public bool IsRequested { get; private set; }

    /// <summary>
    /// Returns whether the tile lies on the tile grid of <paramref name="scale"/> and <paramref name="tileSize"/>.
    /// </summary>
    public bool IsOnGrid(float scale, int tileSize) => Scale == scale && TileSize == tileSize;

    /// <summary>
    /// Returns whether the tile must be rasterized for <paramref name="settings"/>: it is empty, or its pixels differ
    /// from those of <paramref name="settings"/>.
    /// </summary>
    public bool IsOutOfDate(PdfPageTileSettings settings, PdfPanelPage page) => Settings == null || Settings.IsOutOfDate(Destination, settings, page);

    /// <summary>
    /// Records that the tile was rasterized into <paramref name="content"/> with <paramref name="settings"/>, to be
    /// shown on <paramref name="target"/>.
    /// </summary>
    public void SetRasterized(IPdfPanelRasterTarget target, in PdfMemoryBlock content, PdfPageTileSettings settings)
    {
        Target = target;
        Content = content;
        Settings = settings;
        IsRequested = false;
    }

    /// <summary>
    /// Records that a content update request asks for the tile.
    /// </summary>
    public void SetRequested() => IsRequested = true;
}
