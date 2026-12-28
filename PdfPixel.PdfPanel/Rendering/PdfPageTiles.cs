using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Scheduling;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// The tiles of one page: a tile for every grid point of the current tile grid, which covers the requested region of the
/// page, and the shown tiles of earlier grids, each kept while it is in view and the tiles of the current grid over it are
/// not all shown.
/// </summary>
internal sealed class PdfPageTiles
{
    private readonly PdfPanelPage _page;
    private readonly IPdfExecutionObserverFactory _observerFactory;
    private readonly List<PdfPageTile> _tiles = [];
    private float _scale;
    private int _tileSize;
    private PdfIntegerRectangle _grid = PdfIntegerRectangle.Empty;
    private PdfIntegerRectangle _visibleGrid = PdfIntegerRectangle.Empty;
    private PdfRectangle _visibleRegion = PdfRectangle.Empty;

    /// <summary>
    /// Initializes the tiles of <paramref name="page"/>, without any, their observers created by
    /// <paramref name="observerFactory"/>.
    /// </summary>
    public PdfPageTiles(PdfPanelPage page, IPdfExecutionObserverFactory observerFactory)
    {
        _page = page;
        _observerFactory = observerFactory;
    }

    /// <summary>
    /// Gets the settings the page's tiles are drawn with now, or <see langword="null"/> before the first update.
    /// </summary>
    public PdfPageTileSettings? Settings { get; private set; }

    /// <summary>
    /// Gets the scale of the current tile grid.
    /// </summary>
    public float Scale => _scale;

    /// <summary>
    /// Gets the tile size of the current tile grid.
    /// </summary>
    public int TileSize => _tileSize;

    /// <summary>
    /// Gets the rotation the page is shown at, in degrees.
    /// </summary>
    public int Rotation { get; private set; }

    /// <summary>
    /// Gets or sets the states the dynamic annotations are drawn in over the content of the tiles, or
    /// <see langword="null"/> when none are drawn.
    /// </summary>
    public PdfAnnotationStates? DynamicStates { get; set; }

    /// <summary>
    /// Makes the tile grid of the scale of <paramref name="page"/> and <paramref name="tileSize"/> over its requested
    /// region the current one, with an empty tile for each of its grid points the page holds no tile for and
    /// <paramref name="settings"/> the settings the tiles are drawn with. Removes the tiles of the current grid outside
    /// it and the tiles of earlier grids not shown. Cancels the requests asking for tiles of earlier grids or with
    /// settings out of date.
    /// </summary>
    /// <returns>The rasterized tiles removed.</returns>
    public List<PdfPageTile> Update(in PdfPanelFramePage page, PdfPageTileSettings settings, int tileSize)
    {
        float scale = page.Frame.Scale;
        PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, _page.Size.Width, _page.Size.Height);
        PdfRectangle requestedRegion = PdfRectangle.Intersect(PdfPageContentTiler.SnapToTileGrid(page.RequestedRegion, scale, tileSize), pageBounds);
        PdfRectangle visibleRegion = PdfRectangle.Intersect(PdfPageContentTiler.SnapToTileGrid(page.VisibleRegion, scale, tileSize), pageBounds);
        PdfIntegerRectangle grid = PdfPageContentTiler.GetTileGrid(_page, requestedRegion, scale, tileSize);
        PdfIntegerRectangle pagePixels = PdfPageContentTiler.GetPagePixels(_page, scale);

        Settings = settings;
        Rotation = page.Rotation;
        _scale = scale;
        _tileSize = tileSize;
        _grid = grid;
        _visibleGrid = PdfPageContentTiler.GetTileGrid(_page, visibleRegion, scale, tileSize);
        _visibleRegion = visibleRegion;

        List<PdfPageTile> removedTiles = [];

        for (int index = _tiles.Count - 1; index >= 0; index--)
        {
            PdfPageTile tile = _tiles[index];
            bool isOnGrid = tile.IsOnGrid(scale, tileSize);

            if ((isOnGrid && !grid.Contains(tile.GridPoint)) || (!isOnGrid && tile.Target == null))
            {
                Remove(index, removedTiles);
            }
            else if (tile.IsRequestOutOfDate(settings)
                || (!isOnGrid && tile.RequestState != PdfPageTileRequestState.None))
            {
                tile.CancelRequest(CreateObserver());
            }
        }

        for (int row = grid.Top; row < grid.Bottom; row++)
        {
            for (int column = grid.Left; column < grid.Right; column++)
            {
                PdfIntegerPoint gridPoint = new(column, row);

                if (FindTile(scale, tileSize, gridPoint) == null)
                {
                    _tiles.Add(new PdfPageTile(scale, tileSize, gridPoint, PdfPageContentTiler.GetTilePixels(gridPoint, tileSize, pagePixels), CreateObserver()));
                }
            }
        }

        return removedTiles;
    }

    /// <summary>
    /// Returns whether <paramref name="tile"/>, one of the current grid, is in view.
    /// </summary>
    public bool IsVisible(PdfPageTile tile) => _visibleGrid.Contains(tile.GridPoint);

    /// <summary>
    /// Removes the tiles of earlier grids whose part in view is empty or covered by shown tiles of the current grid.
    /// </summary>
    /// <returns>The tiles removed, all rasterized.</returns>
    public List<PdfPageTile> RemoveReplacedTiles()
    {
        List<PdfPageTile> removedTiles = [];

        for (int index = _tiles.Count - 1; index >= 0; index--)
        {
            PdfPageTile tile = _tiles[index];

            if (!tile.IsOnGrid(_scale, _tileSize) && IsReplaced(tile))
            {
                Remove(index, removedTiles);
            }
        }

        return removedTiles;
    }

    /// <summary>
    /// Removes every tile.
    /// </summary>
    /// <returns>The rasterized tiles removed.</returns>
    public List<PdfPageTile> RemoveAll()
    {
        List<PdfPageTile> removedTiles = [];

        for (int index = _tiles.Count - 1; index >= 0; index--)
        {
            Remove(index, removedTiles);
        }

        return removedTiles;
    }

    /// <summary>
    /// Returns the tile at <paramref name="gridPoint"/> of the tile grid of <paramref name="scale"/> and
    /// <paramref name="tileSize"/>, or <see langword="null"/> when the page holds none there.
    /// </summary>
    public PdfPageTile? FindTile(float scale, int tileSize, in PdfIntegerPoint gridPoint)
    {
        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.IsOnGrid(scale, tileSize) && tile.GridPoint == gridPoint)
            {
                return tile;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the tiles of the current grid out of date for <see cref="Settings"/> that no request sent asks for, row
    /// by row.
    /// </summary>
    public List<ContentUpdateTile> GetTilesToRequest()
    {
        List<ContentUpdateTile> tiles = [];

        if (Settings == null)
        {
            return tiles;
        }

        foreach (PdfPageTile tile in GetGridTiles())
        {
            if (tile.RequestState != PdfPageTileRequestState.Sent && tile.IsOutOfDate(Settings, _page))
            {
                tiles.Add(new ContentUpdateTile(tile.GridPoint, tile.Observer));
            }
        }

        return tiles;
    }

    /// <summary>
    /// Returns whether a tile of <paramref name="requestPage"/> is not asked for by a request yet.
    /// </summary>
    public bool HasUnrequestedTiles(ContentUpdatePage requestPage)
    {
        foreach (ContentUpdateTile requestTile in requestPage.Tiles)
        {
            PdfPageTile? tile = FindRequestedTile(_scale, _tileSize, requestTile);

            if (tile != null && tile.RequestState == PdfPageTileRequestState.None)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Records that the next request sent asks for the tiles of <paramref name="requestPage"/>.
    /// </summary>
    public void SetRequested(ContentUpdatePage requestPage)
    {
        foreach (ContentUpdateTile requestTile in requestPage.Tiles)
        {
            FindRequestedTile(_scale, _tileSize, requestTile)?.SetRequested(requestPage);
        }
    }

    /// <summary>
    /// Records that the request asking for the tiles of <paramref name="requestPage"/> was sent.
    /// </summary>
    public void SetSent(ContentUpdatePage requestPage)
    {
        foreach (ContentUpdateTile requestTile in requestPage.Tiles)
        {
            FindRequestedTile(_scale, _tileSize, requestTile)?.SetSent();
        }
    }

    /// <summary>
    /// Records that the request that asked for the tiles of <paramref name="rasterizedTiles"/> ended.
    /// </summary>
    public void EndRequest(PdfPageRasterizedTiles rasterizedTiles)
    {
        foreach (ContentUpdateTile requestTile in rasterizedTiles.RequestTiles)
        {
            FindRequestedTile(rasterizedTiles.Scale, rasterizedTiles.TileSize, requestTile)?.EndRequest(isRasterized: false);
        }

        foreach (PdfPageRasterizedTile rasterizedTile in rasterizedTiles.Tiles)
        {
            FindRequestedTile(rasterizedTiles.Scale, rasterizedTiles.TileSize, rasterizedTile.RequestTile)?.EndRequest(isRasterized: true);
        }
    }

    /// <summary>
    /// Returns the tiles of the current grid row by row.
    /// </summary>
    public List<PdfPageTile> GetGridTiles()
    {
        List<PdfPageTile> tiles = [];

        for (int row = _grid.Top; row < _grid.Bottom; row++)
        {
            for (int column = _grid.Left; column < _grid.Right; column++)
            {
                PdfPageTile? tile = FindTile(_scale, _tileSize, new PdfIntegerPoint(column, row));

                if (tile != null)
                {
                    tiles.Add(tile);
                }
            }
        }

        return tiles;
    }

    /// <summary>
    /// Returns the tiles with a target in drawing order: the tiles of earlier grids, then the tiles of the current one.
    /// </summary>
    public List<PdfPageTile> GetShownTiles()
    {
        List<PdfPageTile> tiles = [];

        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.Target != null && !tile.IsOnGrid(_scale, _tileSize))
            {
                tiles.Add(tile);
            }
        }

        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.Target != null && tile.IsOnGrid(_scale, _tileSize))
            {
                tiles.Add(tile);
            }
        }

        return tiles;
    }

    private bool IsReplaced(PdfPageTile tile)
    {
        PdfRectangle needed = PdfRectangle.Intersect(tile.Destination, _visibleRegion);

        return !needed.HasArea || IsShownOver(needed);
    }

    /// <summary>
    /// Returns whether every tile of the current grid in view that overlaps <paramref name="region"/> has a target.
    /// </summary>
    private bool IsShownOver(in PdfRectangle region)
    {
        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.Target == null
                && tile.IsOnGrid(_scale, _tileSize)
                && IsVisible(tile)
                && PdfRectangle.Intersect(tile.Destination, region).HasArea)
            {
                return false;
            }
        }

        return true;
    }

    private void Remove(int index, List<PdfPageTile> removedTiles)
    {
        PdfPageTile tile = _tiles[index];

        if (tile.IsRasterized)
        {
            removedTiles.Add(tile);
        }

        tile.Dispose();
        _tiles.RemoveAt(index);
    }

    /// <summary>
    /// Returns the tile <paramref name="requestTile"/> was requested for, or <see langword="null"/> when it was removed or
    /// that request cancelled.
    /// </summary>
    private PdfPageTile? FindRequestedTile(float scale, int tileSize, ContentUpdateTile requestTile)
    {
        PdfPageTile? tile = FindTile(scale, tileSize, requestTile.GridPoint);

        if (tile != null && tile.Observer == requestTile.Observer)
        {
            return tile;
        }
        else
        {
            return null;
        }
    }

    private IPdfCancellableExecutionObserver CreateObserver() => _observerFactory.CreateContentObserver(_page.PageNumber);
}
