using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The tile grid over a PDF image's decoded samples: the first sample column of each tile column and the first sample
/// row of each tile row, and the tile size the grid was built with.
/// </summary>
public sealed class PdfTileInfo
{
    private readonly int[] _columnStarts;
    private readonly int[] _rowStarts;

    /// <summary>
    /// Computes the grid dividing an image of <paramref name="imageSize"/> into tiles of <paramref name="tileSize"/>
    /// from its first sample, the last column and row cut at the image's edge; an image without samples has no
    /// tiles.
    /// </summary>
    /// <param name="imageSize">Full size of the image in samples.</param>
    /// <param name="tileSize">Size of a tile in samples.</param>
    public PdfTileInfo(in PdfIntegerSize imageSize, in PdfIntegerSize tileSize)
    {
        ImageSize = imageSize;
        TileSize = tileSize;
        _columnStarts = CreateUniformStarts(imageSize.Width, tileSize.Width);
        _rowStarts = CreateUniformStarts(imageSize.Height, tileSize.Height);
    }

    /// <summary>
    /// Initializes the grid whose tile columns start at <paramref name="columnStarts"/> and whose tile rows start at
    /// <paramref name="rowStarts"/>, each list ending with the image's size along its axis.
    /// </summary>
    /// <param name="columnStarts">The first sample column of each tile column, in increasing order, then the image width.</param>
    /// <param name="rowStarts">The first sample row of each tile row, in increasing order, then the image height.</param>
    /// <param name="tileSize">The size no tile exceeds, which identifies the grid.</param>
    public PdfTileInfo(IReadOnlyList<int> columnStarts, IReadOnlyList<int> rowStarts, in PdfIntegerSize tileSize)
    {
        _columnStarts = CopyStarts(columnStarts, nameof(columnStarts));
        _rowStarts = CopyStarts(rowStarts, nameof(rowStarts));
        ImageSize = new PdfIntegerSize(_columnStarts[_columnStarts.Length - 1], _rowStarts[_rowStarts.Length - 1]);
        TileSize = tileSize;
    }

    /// <summary>
    /// Size of the decoded samples the grid covers; tile positions are in these samples.
    /// </summary>
    public PdfIntegerSize ImageSize { get; }

    /// <summary>
    /// The tile size the grid was built with, which no tile exceeds.
    /// </summary>
    public PdfIntegerSize TileSize { get; }

    /// <summary>
    /// Number of tile columns across the full image width.
    /// </summary>
    public int TilesHorizontal => _columnStarts.Length - 1;

    /// <summary>
    /// Number of tile rows across the full image height.
    /// </summary>
    public int TilesVertical => _rowStarts.Length - 1;

    /// <summary>
    /// Total number of tiles in the grid (<see cref="TilesHorizontal"/> × <see cref="TilesVertical"/>).
    /// </summary>
    public int TotalTiles => TilesHorizontal * TilesVertical;

    /// <summary>
    /// Returns the position and size of the tile at <paramref name="tileIndex"/> in decoded samples.
    /// </summary>
    /// <param name="tileIndex">Zero-based index of the tile in row-major order.</param>
    public PdfIntegerRectangle GetTilePosition(int tileIndex)
    {
        int column = tileIndex % TilesHorizontal;
        int row = tileIndex / TilesHorizontal;

        return new PdfIntegerRectangle(_columnStarts[column], _rowStarts[row], _columnStarts[column + 1], _rowStarts[row + 1]);
    }

    /// <summary>
    /// Returns the columns and rows of the tiles covering <paramref name="imageRegion"/>, as an end-exclusive
    /// rectangle in tile units; empty when the region is empty or the grid has no tiles.
    /// </summary>
    /// <param name="imageRegion">Region in decoded samples, inside the image.</param>
    public PdfIntegerRectangle GetTileRange(in PdfIntegerRectangle imageRegion)
    {
        if (imageRegion.IsEmpty || TotalTiles == 0)
        {
            return PdfIntegerRectangle.Empty;
        }
        else
        {
            return new PdfIntegerRectangle(
                GetTileColumn(imageRegion.Left),
                GetTileRow(imageRegion.Top),
                GetTileColumn(imageRegion.Right - 1) + 1,
                GetTileRow(imageRegion.Bottom - 1) + 1);
        }
    }

    /// <summary>
    /// Returns the tile column holding sample column <paramref name="column"/>.
    /// </summary>
    /// <param name="column">Sample column inside the image.</param>
    public int GetTileColumn(int column) => FindTile(_columnStarts, column);

    /// <summary>
    /// Returns the tile row holding sample row <paramref name="row"/>.
    /// </summary>
    /// <param name="row">Sample row inside the image.</param>
    public int GetTileRow(int row) => FindTile(_rowStarts, row);

    /// <summary>
    /// Returns whether the tile at <paramref name="tileIndex"/> lies inside <paramref name="tileRange"/>.
    /// </summary>
    /// <param name="tileIndex">Zero-based index of the tile in row-major order.</param>
    /// <param name="tileRange">End-exclusive range of tile columns and rows, as returned by <see cref="GetTileRange"/>.</param>
    public bool IsTileInRange(int tileIndex, in PdfIntegerRectangle tileRange)
    {
        int column = tileIndex % TilesHorizontal;
        int row = tileIndex / TilesHorizontal;

        return column >= tileRange.Left
            && column < tileRange.Right
            && row >= tileRange.Top
            && row < tileRange.Bottom;
    }

    /// <summary>
    /// Returns the zero-based row-major index of the tile at <paramref name="column"/> and <paramref name="row"/>.
    /// </summary>
    /// <param name="column">Zero-based tile column.</param>
    /// <param name="row">Zero-based tile row.</param>
    public int GetTileIndex(int column, int row) => (row * TilesHorizontal) + column;

    /// <summary>
    /// Returns the starts of tiles of <paramref name="tileSize"/> from 0, then <paramref name="imageSize"/>; only
    /// <paramref name="imageSize"/>, no tile, when either is not positive.
    /// </summary>
    private static int[] CreateUniformStarts(int imageSize, int tileSize)
    {
        if (imageSize <= 0 || tileSize <= 0)
        {
            return new int[] { Math.Max(imageSize, 0) };
        }

        int tileCount = (imageSize + tileSize - 1) / tileSize;
        var starts = new int[tileCount + 1];

        for (int tile = 0; tile < tileCount; tile++)
        {
            starts[tile] = tile * tileSize;
        }

        starts[tileCount] = imageSize;

        return starts;
    }

    /// <summary>
    /// Copies <paramref name="starts"/>, rejecting a list that is empty, does not start at 0 or decreases.
    /// </summary>
    private static int[] CopyStarts(IReadOnlyList<int> starts, string parameterName)
    {
        if (starts == null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (starts.Count == 0 || starts[0] != 0)
        {
            throw new ArgumentException("Tile starts begin at 0 and end with the image size.", parameterName);
        }

        var copy = new int[starts.Count];

        for (int index = 0; index < copy.Length; index++)
        {
            if (index > 0 && starts[index] < starts[index - 1])
            {
                throw new ArgumentException("Tile starts are in increasing order.", parameterName);
            }

            copy[index] = starts[index];
        }

        return copy;
    }

    /// <summary>
    /// Returns the last tile of <paramref name="starts"/> starting at or before <paramref name="position"/>, past tiles
    /// without samples.
    /// </summary>
    private static int FindTile(int[] starts, int position)
    {
        int lastTile = starts.Length - 2;
        int index = Array.BinarySearch(starts, 0, lastTile + 1, position);

        if (index < 0)
        {
            index = ~index - 1;
        }
        else
        {
            while (index < lastTile && starts[index + 1] == position)
            {
                index++;
            }
        }

        return index;
    }
}
