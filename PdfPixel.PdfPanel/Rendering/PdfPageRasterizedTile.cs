using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Scheduling;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A tile the tiler rasterized, on its way to the panel with the other tiles of its page's pass: where it lies and its
/// pixels, returned to their pool once the panel has read them.
/// </summary>
internal sealed class PdfPageRasterizedTile
{
    /// <summary>
    /// Initializes the tile rasterized for <paramref name="requestTile"/>, its pixels <paramref name="raster"/>, a square
    /// of the tile size.
    /// </summary>
    public PdfPageRasterizedTile(ContentUpdateTile requestTile, PdfPageRaster raster)
    {
        RequestTile = requestTile;
        Raster = raster;
    }

    /// <summary>
    /// Gets the tile of the request it was rasterized for.
    /// </summary>
    public ContentUpdateTile RequestTile { get; }

    /// <summary>
    /// Gets the raster holding the pixels of the tile.
    /// </summary>
    public PdfPageRaster Raster { get; }

    /// <summary>
    /// Gets the pixels of the tile, valid until its raster is released.
    /// </summary>
    public PdfImageSamples Samples => Raster.Samples;
}
