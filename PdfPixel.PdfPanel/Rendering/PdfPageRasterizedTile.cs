using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Caching;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A tile the tiler rasterized, on its way to the panel with the other tiles of its page's pass: where it lies and its
/// pixels, returned to their pool once the panel has read them.
/// </summary>
internal sealed class PdfPageRasterizedTile
{
    /// <summary>
    /// Initializes the tile at <paramref name="gridPoint"/>, its pixels <paramref name="raster"/>, a square of the tile
    /// size.
    /// </summary>
    public PdfPageRasterizedTile(in PdfIntegerPoint gridPoint, PdfPageRaster raster)
    {
        GridPoint = gridPoint;
        Raster = raster;
    }

    /// <summary>
    /// Gets the column and row of the tile on the tile grid of its scale and tile size.
    /// </summary>
    public PdfIntegerPoint GridPoint { get; }

    /// <summary>
    /// Gets the raster holding the pixels of the tile.
    /// </summary>
    public PdfPageRaster Raster { get; }

    /// <summary>
    /// Gets the pixels of the tile, valid until its raster is released.
    /// </summary>
    public PdfImageSamples Samples => Raster.Samples;
}
