using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Caching;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A tile the tiler rasterized, on its way to the panel: where it lies, the settings it was rasterized with and its
/// pixels, which the worker returns to their pool once the panel has read them.
/// </summary>
internal sealed class PdfPageRasterizedTile
{
    /// <summary>
    /// Initializes the tile at <paramref name="gridPoint"/> of <paramref name="pageNumber"/>, its pixels
    /// <paramref name="raster"/>, a square of the tile size.
    /// </summary>
    public PdfPageRasterizedTile(
        int pageNumber,
        float scale,
        in PdfIntegerPoint gridPoint,
        PdfPageTileSettings settings,
        PdfPageRaster raster)
    {
        PageNumber = pageNumber;
        Scale = scale;
        GridPoint = gridPoint;
        Settings = settings;
        Raster = raster;
    }

    /// <summary>
    /// Gets the number of the page the tile belongs to.
    /// </summary>
    public int PageNumber { get; }

    /// <summary>
    /// Gets the scale the tile was rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Gets the edge length of the tile in device pixels.
    /// </summary>
    public int TileSize => Samples.Width;

    /// <summary>
    /// Gets the column and row of the tile on the tile grid of its scale and tile size.
    /// </summary>
    public PdfIntegerPoint GridPoint { get; }

    /// <summary>
    /// Gets the settings the tile was rasterized with.
    /// </summary>
    public PdfPageTileSettings Settings { get; }

    /// <summary>
    /// Gets the raster holding the pixels of the tile.
    /// </summary>
    public PdfPageRaster Raster { get; }

    /// <summary>
    /// Gets the pixels of the tile, valid until its raster is released.
    /// </summary>
    public PdfImageSamples Samples => Raster.Samples;
}
