using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Scheduling;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// One tile of a page on the tile grid of a scale and tile size, covering at least the part of its grid cell on the
/// page (<see cref="PdfPageContentTiler.GetTilePixels"/>): its rasterized content and the settings it was
/// rasterized with, empty until it is rasterized, and, while it is in view, the host's target the content is shown on
/// with the page's overlay drawn over it, content and target of the tile's own size.
/// </summary>
internal sealed class PdfPageTile : IDisposable
{
    private ContentUpdatePage? _requestPage;
    private PdfPageRasterizedTile? _rasterizedTile;

    /// <summary>
    /// Initializes an empty tile at <paramref name="gridPoint"/> of the tile grid of <paramref name="scale"/> and
    /// <paramref name="tileSize"/>, covering <paramref name="pixels"/> of the page, that owns
    /// <paramref name="observer"/>.
    /// </summary>
    public PdfPageTile(float scale, int tileSize, in PdfIntegerPoint gridPoint, in PdfIntegerRectangle pixels, IPdfCancellableExecutionObserver observer)
    {
        Observer = observer;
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
    public bool IsRasterized => _rasterizedTile != null;

    /// <summary>
    /// Gets or sets the host's target the tile is shown on, or <see langword="null"/> while it is empty or out of view.
    /// </summary>
    public IPdfPanelRasterTarget? Target { get; set; }

    /// <summary>
    /// Gets the rasterized pixels of the tile, without the overlay, in the layout of a target, or
    /// <see langword="null"/> while it is empty.
    /// </summary>
    public PdfMemoryBlock? Content => _rasterizedTile?.Content;

    /// <summary>
    /// Gets the settings the tile was rasterized with, or <see langword="null"/> while it is empty.
    /// </summary>
    public PdfPageTileSettings? Settings { get; private set; }

    /// <summary>
    /// Gets the observer the tile is rasterized and drawn with, cancelled when the tile is removed.
    /// </summary>
    public IPdfCancellableExecutionObserver Observer { get; private set; }

    /// <summary>
    /// Gets where the request to rasterize the tile stands.
    /// </summary>
    public PdfPageTileRequestState RequestState { get; private set; }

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
    /// Records that the tile was rasterized as <paramref name="rasterizedTile"/>, which it then owns, with
    /// <paramref name="settings"/>, and disposes the one it had.
    /// </summary>
    public void SetRasterized(PdfPageRasterizedTile rasterizedTile, PdfPageTileSettings settings)
    {
        _rasterizedTile?.Dispose();
        _rasterizedTile = rasterizedTile;
        Settings = settings;
    }

    /// <summary>
    /// Returns whether a request asks for the tile with settings that give other pixels than <paramref name="settings"/>.
    /// </summary>
    public bool IsRequestOutOfDate(PdfPageTileSettings settings)
    {
        return RequestState != PdfPageTileRequestState.None
            && _requestPage != null
            && _requestPage.ResolveSettings().IsOutOfDate(Destination, settings, _requestPage.Page);
    }

    /// <summary>
    /// Records that the next request sent asks for the tile as one of <paramref name="requestPage"/>.
    /// </summary>
    public void SetRequested(ContentUpdatePage requestPage)
    {
        RequestState = PdfPageTileRequestState.Pending;
        _requestPage = requestPage;
    }

    /// <summary>
    /// Records that the request asking for the tile was sent.
    /// </summary>
    public void SetSent() => RequestState = PdfPageTileRequestState.Sent;

    /// <summary>
    /// Records that the request asking for the tile ended; the next one asks for it again unless
    /// <paramref name="isRasterized"/>.
    /// </summary>
    public void EndRequest(bool isRasterized)
    {
        if (isRasterized)
        {
            RequestState = PdfPageTileRequestState.None;
        }
        else
        {
            RequestState = PdfPageTileRequestState.Pending;
        }
    }

    /// <summary>
    /// Cancels the request asking for the tile; <paramref name="observer"/>, which the tile then owns, replaces its
    /// observer.
    /// </summary>
    public void CancelRequest(IPdfCancellableExecutionObserver observer)
    {
        Observer.Cancel();
        Observer.Dispose();
        Observer = observer;
        RequestState = PdfPageTileRequestState.None;
        _requestPage = null;
    }

    /// <summary>
    /// Cancels the rasterization of the tile and releases its content.
    /// </summary>
    public void Dispose()
    {
        Observer.Cancel();
        Observer.Dispose();
        _rasterizedTile?.Dispose();
        _rasterizedTile = null;
    }
}
