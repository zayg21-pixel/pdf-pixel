using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// The tiles of one page the tiler rasterized in one pass, on their way to the panel: the page, the scale, tile size and
/// settings they were rasterized with, and each tile's grid point and pixels, returned to their pool once the panel has
/// read them. A pass cancelled midway holds the tiles rasterized before.
/// </summary>
internal sealed class PdfPageRasterizedTiles
{
    /// <summary>
    /// Initializes the tiles <paramref name="tiles"/> of <paramref name="pageNumber"/>, rasterized at
    /// <paramref name="scale"/> and <paramref name="tileSize"/> with <paramref name="settings"/>.
    /// </summary>
    public PdfPageRasterizedTiles(int pageNumber, float scale, int tileSize, PdfPageTileSettings settings, IReadOnlyList<PdfPageRasterizedTile> tiles)
    {
        PageNumber = pageNumber;
        Scale = scale;
        TileSize = tileSize;
        Settings = settings;
        Tiles = tiles;
    }

    /// <summary>
    /// Gets the number of the page the tiles belong to.
    /// </summary>
    public int PageNumber { get; }

    /// <summary>
    /// Gets the scale the tiles were rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Gets the edge length of the tiles in device pixels.
    /// </summary>
    public int TileSize { get; }

    /// <summary>
    /// Gets the settings the tiles were rasterized with.
    /// </summary>
    public PdfPageTileSettings Settings { get; }

    /// <summary>
    /// Gets the tiles rasterized, in the order they were rasterized.
    /// </summary>
    public IReadOnlyList<PdfPageRasterizedTile> Tiles { get; }
}
