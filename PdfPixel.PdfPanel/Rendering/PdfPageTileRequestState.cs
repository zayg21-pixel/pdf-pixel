namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Where the request to rasterize a tile stands.
/// </summary>
internal enum PdfPageTileRequestState
{
    /// <summary>
    /// No request asks for the tile.
    /// </summary>
    None,

    /// <summary>
    /// The next request sent asks for the tile.
    /// </summary>
    Pending,

    /// <summary>
    /// A request sent asks for the tile and has not ended.
    /// </summary>
    Sent
}
