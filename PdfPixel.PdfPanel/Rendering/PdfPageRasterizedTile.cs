using PdfPixel.Memory;
using PdfPixel.PdfPanel.Scheduling;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A tile the tiler rasterized: where it lies and its content, returned to its pool when disposed. It reaches the panel
/// with the other tiles of its page's pass, and the panel owns it from then on.
/// </summary>
internal sealed class PdfPageRasterizedTile : IDisposable
{
    /// <summary>
    /// Initializes the tile rasterized for <paramref name="requestTile"/> into <paramref name="content"/>, which it owns.
    /// </summary>
    public PdfPageRasterizedTile(ContentUpdateTile requestTile, in PdfMemoryBlock content)
    {
        RequestTile = requestTile;
        Content = content;
    }

    /// <summary>
    /// Gets the tile of the request it was rasterized for.
    /// </summary>
    public ContentUpdateTile RequestTile { get; }

    /// <summary>
    /// Gets the pixels of the tile, without the overlay, in the layout of a target; valid until the tile is disposed.
    /// </summary>
    public PdfMemoryBlock Content { get; }

    /// <inheritdoc />
    public void Dispose() => Content.Dispose();
}
