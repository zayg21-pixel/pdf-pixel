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
public sealed class PdfImageTileRowReader : IPdfImageRowReader
{
    private readonly IPdfImageDecoder _decoder;
    private readonly bool _readsAlpha;
    private readonly bool _invertsSamples;
    private readonly PdfTileInfo _grid;
    private readonly IPdfExecutionObserver _observer;
    private readonly int _columnStart;
    private readonly int _columnEnd;
    private readonly int _rowStart;
    private readonly int _pixelBits;
    private readonly int _firstTileColumn;
    private readonly PdfImageTile?[] _tiles;
    private readonly PdfMemoryBlock _row;
    private int _tileRow = -1;

    /// <summary>
    /// Initializes a reader of <paramref name="window"/> of the tiles <paramref name="decoder"/> selected as
    /// <paramref name="samples"/>, its row rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until <see cref="Dispose"/>.
    /// </summary>
    /// <param name="decoder">The decoder whose tiles are read.</param>
    /// <param name="readsAlpha">Whether the decoder's alpha tiles are read instead of its color tiles.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="samples">The samples the decoder selected.</param>
    /// <param name="observer">Observer notified as tiles are decoded, which can cancel it.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="memoryPool">The pool the row is rented from.</param>
    /// <param name="memoryCategory">The category the row is rented in.</param>
    public PdfImageTileRowReader(
        IPdfImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        IPdfExecutionObserver observer,
        in PdfIntegerRectangle window,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (decoder == null)
        {
            throw new ArgumentNullException(nameof(decoder));
        }

        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        _decoder = decoder;
        _readsAlpha = readsAlpha;
        _invertsSamples = invertsSamples;
        _grid = samples.Grid;
        _observer = observer;
        _columnStart = window.Left;
        _columnEnd = window.Right;
        _rowStart = window.Top;
        _pixelBits = samples.ComponentCount * samples.BitsPerComponent;
        _firstTileColumn = _columnStart / _grid.TileWidth;
        _tiles = new PdfImageTile?[((_columnEnd - 1) / _grid.TileWidth) - _firstTileColumn + 1];
        RowCount = window.Height;
        RowLength = ((window.Width * _pixelBits) + 7) / 8;
        _row = memoryPool.Rent(RowLength, memoryCategory);
    }

    /// <inheritdoc />
    public int RowCount { get; }

    /// <inheritdoc />
    public int RowLength { get; }

    /// <inheritdoc />
    /// <remarks>
    /// Tiles that cannot be produced read as zero.
    /// </remarks>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        int row = _rowStart + rowIndex;
        int tileRow = row / _grid.TileHeight;
        Span<byte> rowBytes = _row.Memory.Span;

        if (tileRow != _tileRow)
        {
            LoadTiles(tileRow);
        }

        for (int index = 0; index < _tiles.Length; index++)
        {
            int tileColumn = _firstTileColumn + index;
            int columnStart = Math.Max(_columnStart, tileColumn * _grid.TileWidth);
            int columnEnd = Math.Min(_columnEnd, (tileColumn + 1) * _grid.TileWidth);
            int destinationBit = (columnStart - _columnStart) * _pixelBits;
            int bitCount = (columnEnd - columnStart) * _pixelBits;
            PdfImageTile? tile = _tiles[index];

            if (tile == null)
            {
                PdfImageRowBits.ClearBits(rowBytes, destinationBit, bitCount);
                continue;
            }

            PdfImageTile view = tile.Value;

            PdfImageRowBits.CopyBits(view.GetRow(row), (columnStart - view.ColumnOrigin) * _pixelBits, rowBytes, destinationBit, bitCount);
        }

        if (_invertsSamples)
        {
            PdfImageRowBits.InvertBits(rowBytes);
        }

        return rowBytes;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void LoadTiles(int tileRow)
    {
        for (int index = 0; index < _tiles.Length; index++)
        {
            int tileIndex = _grid.GetTileIndex(_firstTileColumn + index, tileRow);

            if (_readsAlpha)
            {
                _tiles[index] = _decoder.GetAlphaTile(tileIndex, _observer);
            }
            else
            {
                _tiles[index] = _decoder.GetTile(tileIndex, _observer);
            }
        }

        _tileRow = tileRow;
    }

    /// <inheritdoc />
    public void Dispose() => _row.Dispose();
}
