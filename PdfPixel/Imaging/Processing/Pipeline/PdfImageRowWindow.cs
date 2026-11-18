using System;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// The sample rows of a window of an image source in the order its pipeline reads them, from the bottom of the grid
/// up when the image is read upside down.
/// </summary>
public sealed class PdfImageRowWindow : IPdfImageRowSource
{
    private readonly PdfImageTileRowReader _reader;
    private readonly int _rowStart;
    private readonly int _gridHeight;
    private readonly bool _readsBottomUp;

    /// <summary>
    /// Initializes the window of <paramref name="rowCount"/> rows from <paramref name="rowStart"/> read by
    /// <paramref name="reader"/>, counted from the bottom of a grid <paramref name="gridHeight"/> rows high when
    /// <paramref name="readsBottomUp"/> is set.
    /// </summary>
    public PdfImageRowWindow(PdfImageTileRowReader reader, int rowStart, int rowCount, int gridHeight, bool readsBottomUp)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _rowStart = rowStart;
        RowCount = rowCount;
        _gridHeight = gridHeight;
        _readsBottomUp = readsBottomUp;
    }

    /// <inheritdoc />
    public int RowCount { get; }

    /// <inheritdoc />
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        int orientedRow = _rowStart + rowIndex;
        int sampleRow = _readsBottomUp ? _gridHeight - 1 - orientedRow : orientedRow;

        return _reader.ReadRow(sampleRow);
    }
}
