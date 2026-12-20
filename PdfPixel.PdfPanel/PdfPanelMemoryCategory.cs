namespace PdfPixel.PdfPanel;

/// <summary>
/// The <see cref="Memory.PdfMemoryPool"/> categories the panel rents in, from 64.
/// </summary>
public enum PdfPanelMemoryCategory
{
    /// <summary>
    /// No panel category.
    /// </summary>
    None = 0,

    /// <summary>
    /// The pixels the tiler and the thumbnail rasterizer draw on, kept as long as they are.
    /// </summary>
    Surfaces = 64,

    /// <summary>
    /// Rasterized tiles on their way to the panel, until they are written into their targets.
    /// </summary>
    Tiles = 65,

    /// <summary>
    /// Rasterized thumbnails on their way to the panel, until they are written into their targets.
    /// </summary>
    Thumbnails = 66,

    /// <summary>
    /// The content of the panel's tiles, kept as long as the tiles are.
    /// </summary>
    TileContent = 67
}
