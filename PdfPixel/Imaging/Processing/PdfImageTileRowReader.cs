using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// Reads a window of an image source's samples from its decoder's tiles, row by row, packed from bit 0, every bit
/// complemented when the reader inverts its samples.
/// </summary>
internal sealed class PdfImageTileRowReader : IPdfImageRowReader
{
    private readonly PdfTiledImageDecoder _decoder;
    private readonly bool _readsAlpha;
    private readonly PdfTileInfo _grid;
    private readonly IPdfExecutionObserver _observer;
    private readonly int _firstTileColumn;
    private readonly PdfImageTile?[] _tiles;
    private readonly int[] _tileColumnStarts;
    private readonly int[] _tileColumnEnds;
    private readonly PdfImageWindowRow _row;
    private int _tileRowTop;
    private int _tileRowBottom;

    /// <summary>
    /// Initializes a reader of <paramref name="window"/> of the tiles <paramref name="decoder"/> selected as
    /// <paramref name="samples"/> on <paramref name="grid"/>, its row rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until <see cref="Dispose"/>.
    /// </summary>
    /// <param name="decoder">The decoder whose tiles are read.</param>
    /// <param name="readsAlpha">Whether the decoder's alpha tiles are read instead of its color tiles.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="samples">The samples the decoder selected.</param>
    /// <param name="grid">The tile grid over the samples.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="observer">Observer notified as tiles are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the row is rented from.</param>
    /// <param name="memoryCategory">The category the row is rented in.</param>
    public PdfImageTileRowReader(
        PdfTiledImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        PdfTileInfo grid,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        _decoder = decoder;
        _readsAlpha = readsAlpha;
        _grid = grid;
        _observer = observer;
        _firstTileColumn = grid.GetTileColumn(window.Left);
        _row = new PdfImageWindowRow(samples, window, invertsSamples, memoryPool, memoryCategory);

        int tileCount = grid.GetTileColumn(window.Right - 1) - _firstTileColumn + 1;

        _tiles = new PdfImageTile?[tileCount];
        _tileColumnStarts = new int[tileCount];
        _tileColumnEnds = new int[tileCount];

        for (int index = 0; index < tileCount; index++)
        {
            PdfIntegerRectangle tileBounds = grid.GetTilePosition(grid.GetTileIndex(_firstTileColumn + index, 0));

            _tileColumnStarts[index] = Math.Max(_row.ColumnStart, tileBounds.Left);
            _tileColumnEnds[index] = Math.Min(_row.ColumnEnd, tileBounds.Right);
        }
    }

    /// <inheritdoc />
    public int RowCount => _row.RowCount;

    /// <inheritdoc />
    public int RowLength => _row.Length;

    /// <inheritdoc />
    /// <remarks>
    /// Tiles that cannot be produced read as zero.
    /// </remarks>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        int row = _row.RowStart + rowIndex;

        if (row < _tileRowTop || row >= _tileRowBottom)
        {
            LoadTiles(_grid.GetTileRow(row));
        }

        for (int index = 0; index < _tiles.Length; index++)
        {
            int columnStart = _tileColumnStarts[index];
            int columnEnd = _tileColumnEnds[index];
            PdfImageTile? tile = _tiles[index];

            if (tile == null)
            {
                _row.ClearColumns(columnStart, columnEnd);
            }
            else
            {
                PdfImageTile view = tile.Value;

                _row.CopyColumns(view.GetRow(row), view.ColumnOrigin, columnStart, columnEnd);
            }
        }

        return _row.Complete();
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void LoadTiles(int tileRow)
    {
        for (int index = 0; index < _tiles.Length; index++)
        {
            _tiles[index] = _decoder.GetTile(_grid.GetTileIndex(_firstTileColumn + index, tileRow), _readsAlpha, _observer);
        }

        PdfIntegerRectangle tileBounds = _grid.GetTilePosition(_grid.GetTileIndex(_firstTileColumn, tileRow));

        _tileRowTop = tileBounds.Top;
        _tileRowBottom = tileBounds.Bottom;
    }

    /// <inheritdoc />
    public void Dispose() => _row.Dispose();
}
