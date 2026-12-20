using PdfPixel.Annotations;
using PdfPixel.Geometry;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// The tiles of one page: a tile for every grid point of the current tile grid, and the rasterized tiles of earlier
/// grids, each kept while it is in view and the tiles of the current grid over it are not all rasterized.
/// </summary>
internal sealed class PdfPageTiles
{
    private readonly List<PdfPageTile> _tiles = [];
    private float _scale;
    private int _tileSize;
    private PdfIntegerRectangle _grid = PdfIntegerRectangle.Empty;
    private PdfRectangle _visibleRegion = PdfRectangle.Empty;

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
    /// Makes <paramref name="grid"/> of the tile grid of <paramref name="scale"/> and <paramref name="tileSize"/> over the
    /// page pixels <paramref name="pagePixels"/> the current one, with an empty tile for each of its grid points the page
    /// holds no tile for, <paramref name="visibleRegion"/>, in content coordinates, the part of the page in view,
    /// <paramref name="rotation"/> the rotation the page is shown at and <paramref name="settings"/> the settings the
    /// tiles are drawn with. Removes the tiles of the current grid outside it, the empty tiles of earlier grids and the
    /// tiles of earlier grids replaced.
    /// </summary>
    /// <returns>The rasterized tiles removed.</returns>
    public List<PdfPageTile> Update(
        float scale,
        int tileSize,
        in PdfIntegerRectangle grid,
        in PdfIntegerRectangle pagePixels,
        in PdfRectangle visibleRegion,
        int rotation,
        PdfPageTileSettings settings)
    {
        Settings = settings;
        Rotation = rotation;
        _scale = scale;
        _tileSize = tileSize;
        _grid = grid;
        _visibleRegion = visibleRegion;

        List<PdfPageTile> removedTiles = [];

        for (int index = _tiles.Count - 1; index >= 0; index--)
        {
            PdfPageTile tile = _tiles[index];
            bool isOnGrid = tile.IsOnGrid(scale, tileSize);

            if ((isOnGrid && !Contains(grid, tile.GridPoint)) || (!isOnGrid && !tile.IsRasterized))
            {
                Remove(index, removedTiles);
            }
        }

        for (int row = grid.Top; row < grid.Bottom; row++)
        {
            for (int column = grid.Left; column < grid.Right; column++)
            {
                PdfIntegerPoint gridPoint = new(column, row);

                if (FindTile(scale, tileSize, gridPoint) == null)
                {
                    _tiles.Add(new PdfPageTile(scale, tileSize, gridPoint, PdfPageContentTiler.GetTilePixels(gridPoint, tileSize, pagePixels)));
                }
            }
        }

        removedTiles.AddRange(RemoveReplacedTiles());

        return removedTiles;
    }

    /// <summary>
    /// Removes the tiles of earlier grids whose part in view is empty or covered by rasterized tiles of the current
    /// grid.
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
    /// Returns whether a tile of the current grid at <paramref name="gridPoints"/> is not asked for by a request yet.
    /// </summary>
    public bool HasUnrequestedTiles(IReadOnlyList<PdfIntegerPoint> gridPoints)
    {
        foreach (PdfIntegerPoint gridPoint in gridPoints)
        {
            PdfPageTile? tile = FindTile(_scale, _tileSize, gridPoint);

            if (tile != null && !tile.IsRequested)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Records that a request asks for the tiles of the current grid at <paramref name="gridPoints"/>.
    /// </summary>
    public void SetRequested(IReadOnlyList<PdfIntegerPoint> gridPoints)
    {
        foreach (PdfIntegerPoint gridPoint in gridPoints)
        {
            FindTile(_scale, _tileSize, gridPoint)?.SetRequested();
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
    /// Returns the rasterized tiles in drawing order: the tiles of earlier grids, then the tiles of the current one.
    /// </summary>
    public List<PdfPageTile> GetRasterizedTiles()
    {
        List<PdfPageTile> tiles = [];

        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.IsRasterized && !tile.IsOnGrid(_scale, _tileSize))
            {
                tiles.Add(tile);
            }
        }

        foreach (PdfPageTile tile in _tiles)
        {
            if (tile.IsRasterized && tile.IsOnGrid(_scale, _tileSize))
            {
                tiles.Add(tile);
            }
        }

        return tiles;
    }

    private static bool Contains(in PdfIntegerRectangle grid, in PdfIntegerPoint gridPoint)
    {
        return gridPoint.X >= grid.Left
            && gridPoint.X < grid.Right
            && gridPoint.Y >= grid.Top
            && gridPoint.Y < grid.Bottom;
    }

    private static bool HasArea(in PdfRectangle rectangle) => rectangle.Width > 0 && rectangle.Height > 0;

    private bool IsReplaced(PdfPageTile tile)
    {
        PdfRectangle needed = PdfRectangle.Intersect(tile.Destination, _visibleRegion);

        return !HasArea(needed) || IsRasterizedOver(needed);
    }

    /// <summary>
    /// Returns whether every tile of the current grid that overlaps <paramref name="region"/> is rasterized.
    /// </summary>
    private bool IsRasterizedOver(in PdfRectangle region)
    {
        foreach (PdfPageTile tile in _tiles)
        {
            if (!tile.IsRasterized
                && tile.IsOnGrid(_scale, _tileSize)
                && HasArea(PdfRectangle.Intersect(tile.Destination, region)))
            {
                return false;
            }
        }

        return true;
    }

    private void Remove(int index, List<PdfPageTile> removedTiles)
    {
        if (_tiles[index].IsRasterized)
        {
            removedTiles.Add(_tiles[index]);
        }

        _tiles.RemoveAt(index);
    }
}
