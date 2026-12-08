using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Content tiles of the panel's pages, the only cache of them: which tiles each page needs at the current view, and
/// the host's target every tile received was drawn on, rented from its <see cref="IPdfPanelRasterTargetFactory"/> and
/// returned to it when the tile is released. A tile of an earlier scale stays shown until it is out of view or the
/// tiles of the current scale over it are rasterized, and is released at that moment, so the next tile rasterized
/// reuses its target.
/// </summary>
public sealed class PdfPanelTiles : IDisposable
{
    private readonly PdfPanelDocument _panelDocument;
    private readonly IPdfPanelRasterTargetFactory _targetFactory;
    private readonly Dictionary<int, PdfPageTiles> _pages = [];
    private readonly HashSet<int> _changedPageNumbers = [];

    internal PdfPanelTiles(PdfPanelDocument panelDocument, IPdfPanelRasterTargetFactory targetFactory)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _targetFactory = targetFactory ?? throw new ArgumentNullException(nameof(targetFactory));
        _panelDocument.TilesRasterized += OnTilesRasterized;
    }

    /// <summary>
    /// Raised on the UI thread when the tiles <see cref="GetTiles"/> returns for a page changed.
    /// </summary>
    public event EventHandler<PdfPanelTilesChangedEventArgs>? TilesChanged;

    /// <summary>
    /// Returns the rasterized tiles of <paramref name="page"/> in drawing order: the tiles of earlier scales, then the
    /// tiles of the current scale over them, each destination snapped to whole panel pixels by the page's
    /// <see cref="PdfPanelFramePage.ContentToPanel"/>, so neighboring tiles share their edges at any scale.
    /// </summary>
    public IReadOnlyList<PdfPanelTile> GetTiles(in PdfPanelFramePage page)
    {
        List<PdfPanelTile> tiles = [];

        if (_pages.TryGetValue(page.PageNumber, out PdfPageTiles? pageTiles))
        {
            foreach (PdfPageTile tile in pageTiles.GetRasterizedTiles())
            {
                if (tile.Target != null)
                {
                    tiles.Add(new PdfPanelTile(tile.Target, PdfSnapGrid.SnapToWholeDevicePixels(tile.Destination, page.ContentToPanel)));
                }
            }
        }

        return tiles;
    }

    /// <summary>
    /// Brings the tiles of the visible regions of <paramref name="pages"/> to the tile grid of <paramref name="scale"/>
    /// and <paramref name="tileSize"/>, releases the tiles of the pages no longer among them and returns the request
    /// pages with the tiles each page still needs for its settings in <paramref name="pageSettings"/>, at the same
    /// index: the empty ones and the ones rasterized with other settings.
    /// </summary>
    internal ContentUpdatePage[] Update(RequestPageInfo[] pages, PdfPageTileSettings[] pageSettings, float scale, int tileSize)
    {
        HashSet<int> pageNumbers = [];
        var requestPages = new ContentUpdatePage[pages.Length];

        for (int pageIndex = 0; pageIndex < pages.Length; pageIndex++)
        {
            RequestPageInfo page = pages[pageIndex];
            PdfPageTileSettings settings = pageSettings[pageIndex];
            pageNumbers.Add(page.PageNumber);

            if (!_pages.TryGetValue(page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles = new PdfPageTiles();
                _pages.Add(page.PageNumber, pageTiles);
            }

            PdfIntegerRectangle grid = PdfPageContentTiler.GetTileGrid(page.Page, page.VisibleRegion, scale, tileSize);
            ReleaseTiles(page.PageNumber, pageTiles.Update(scale, tileSize, grid, page.VisibleRegion, settings));

            List<PdfIntegerPoint> gridPoints = [];

            foreach (PdfPageTile tile in pageTiles.GetGridTiles())
            {
                if (tile.IsOutOfDate(settings, page.Page))
                {
                    gridPoints.Add(tile.GridPoint);
                }
            }

            requestPages[pageIndex] = new ContentUpdatePage(page.Page, page.Rotation, settings, gridPoints);
        }

        List<int> removedPageNumbers = [];

        foreach (int pageNumber in _pages.Keys)
        {
            if (!pageNumbers.Contains(pageNumber))
            {
                removedPageNumbers.Add(pageNumber);
            }
        }

        foreach (int pageNumber in removedPageNumbers)
        {
            RemovePage(pageNumber);
        }

        RaiseTilesChanged();

        return requestPages;
    }

    /// <summary>
    /// Returns whether a tile at the grid points of <paramref name="page"/> is not asked for by a request yet.
    /// </summary>
    internal bool HasUnrequestedTiles(ContentUpdatePage page)
    {
        return _pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles)
            && pageTiles.HasUnrequestedTiles(page.GridPoints);
    }

    /// <summary>
    /// Records that a request asks for the tiles at the grid points of <paramref name="pages"/>.
    /// </summary>
    internal void SetRequested(ContentUpdatePage[] pages)
    {
        foreach (ContentUpdatePage page in pages)
        {
            if (_pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles.SetRequested(page.GridPoints);
            }
        }
    }

    /// <summary>
    /// Releases the tiles of every page.
    /// </summary>
    internal void Clear()
    {
        List<int> pageNumbers = [.. _pages.Keys];

        foreach (int pageNumber in pageNumbers)
        {
            RemovePage(pageNumber);
        }

        RaiseTilesChanged();
    }

    private void RemovePage(int pageNumber)
    {
        PdfPageTiles pageTiles = _pages[pageNumber];
        _pages.Remove(pageNumber);

        ReleaseTiles(pageNumber, pageTiles.RemoveAll());
    }

    /// <summary>
    /// Returns the targets of <paramref name="tiles"/>, which belong to the page of <paramref name="pageNumber"/> and
    /// are no longer held, to the target factory.
    /// </summary>
    private void ReleaseTiles(int pageNumber, List<PdfPageTile> tiles)
    {
        if (tiles.Count == 0)
        {
            return;
        }

        ReturnTargets(tiles);
        _changedPageNumbers.Add(pageNumber);
    }

    private void ReturnTargets(List<PdfPageTile> tiles)
    {
        foreach (PdfPageTile tile in tiles)
        {
            if (tile.Target != null)
            {
                _targetFactory.Release(tile.Target);
            }
        }
    }

    private void RaiseTilesChanged()
    {
        if (_changedPageNumbers.Count == 0)
        {
            return;
        }

        int[] pageNumbers = [.. _changedPageNumbers];
        _changedPageNumbers.Clear();

        foreach (int pageNumber in pageNumbers)
        {
            TilesChanged?.Invoke(this, new PdfPanelTilesChangedEventArgs(pageNumber));
        }
    }

    /// <summary>
    /// Writes <paramref name="tiles"/>, rasterized together for one page at one scale and tile size, into the targets
    /// of the tiles their page still holds at their grid points, renting a target for an empty tile and releasing the
    /// tiles each one replaces, and raises <see cref="TilesChanged"/> once for the page. Skips the tiles rasterized with
    /// settings out of date for the page's current ones, from a request a later one replaced.
    /// </summary>
    private void OnTilesRasterized(IReadOnlyList<PdfPageRasterizedTile> tiles)
    {
        PdfPageRasterizedTile first = tiles[0];

        if (!_pages.TryGetValue(first.PageNumber, out PdfPageTiles? pageTiles) || pageTiles.Settings == null)
        {
            return;
        }

        PdfPanelPage page = _panelDocument.Pages[first.PageNumber - 1];

        foreach (PdfPageRasterizedTile tile in tiles)
        {
            PdfPageTile? pageTile = pageTiles.FindTile(tile.Scale, tile.TileSize, tile.GridPoint);

            if (pageTile == null || tile.Settings.IsOutOfDate(pageTile.Destination, pageTiles.Settings, page))
            {
                continue;
            }

            IPdfPanelRasterTarget? rasterTarget = pageTile.Target;

            if (rasterTarget == null)
            {
                rasterTarget = _targetFactory.Rent(tile.TileSize, tile.TileSize);
            }

            rasterTarget.Write(tile.Samples);
            pageTile.SetRasterized(rasterTarget, tile.Settings);
            ReturnTargets(pageTiles.RemoveReplacedTiles());
        }

        _changedPageNumbers.Add(first.PageNumber);
        RaiseTilesChanged();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _panelDocument.TilesRasterized -= OnTilesRasterized;

        foreach (PdfPageTiles pageTiles in _pages.Values)
        {
            ReturnTargets(pageTiles.RemoveAll());
        }

        _pages.Clear();
    }
}
