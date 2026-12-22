namespace PdfPixel.Jpx;

/// <summary>
/// Represents the position of a tile in the tile grid.
/// </summary>
public sealed class JpxTileHeader
{
    /// <summary>
    /// Gets or sets the tile index (Isot parameter).
    /// </summary>
    public ushort TileIndex { get; internal set; }

    /// <summary>
    /// Gets the X coordinate of this tile in the tile grid.
    /// </summary>
    public int TileX => TileIndex % TilesHorizontal;

    /// <summary>
    /// Gets the Y coordinate of this tile in the tile grid.
    /// </summary>
    public int TileY => TileIndex / TilesHorizontal;

    /// <summary>
    /// Gets or sets the number of horizontal tiles (calculated from main header).
    /// </summary>
    public int TilesHorizontal { get; internal set; }

    /// <summary>
    /// Gets or sets the number of vertical tiles (calculated from main header).
    /// </summary>
    public int TilesVertical { get; internal set; }
}
