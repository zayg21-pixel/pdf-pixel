using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// Reads a window of an image source's samples straight from its decoder's rows, decoding every row above the window
/// too and caching none, packed from bit 0, every bit complemented when the reader inverts its samples.
/// </summary>
internal sealed class PdfImageStreamRowReader : IPdfImageRowReader
{
    private readonly PdfRowImageDecoder _decoder;
    private readonly bool _invertsSamples;
    private readonly IPdfExecutionObserver _observer;
    private readonly ILogger _logger;
    private readonly int _rowStart;
    private readonly int _sourceBit;
    private readonly int _bitCount;
    private readonly int _imageHeight;
    private readonly PdfMemoryBlock _sourceRow;
    private readonly PdfMemoryBlock _row;
    private int _nextSourceRow;
    private bool _rowsEnded;

    /// <summary>
    /// Initializes a reader of <paramref name="window"/> of the rows <paramref name="decoder"/> decodes as
    /// <paramref name="samples"/>, its rows rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until <see cref="Dispose"/>.
    /// </summary>
    /// <param name="decoder">The decoder whose rows are read.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="samples">The samples the decoder selected.</param>
    /// <param name="observer">Observer notified as rows are decoded, which can cancel it.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="memoryPool">The pool the rows are rented from.</param>
    /// <param name="memoryCategory">The category the rows are rented in.</param>
    public PdfImageStreamRowReader(
        PdfRowImageDecoder decoder,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        IPdfExecutionObserver observer,
        in PdfIntegerRectangle window,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        int pixelBits = samples.ComponentCount * samples.BitsPerComponent;
        PdfIntegerSize sampleSize = samples.Grid.ImageSize;

        _decoder = decoder;
        _invertsSamples = invertsSamples;
        _observer = observer;
        _logger = decoder.Image.Document.LoggerFactory.CreateLogger<PdfImageStreamRowReader>();
        _rowStart = window.Top;
        _sourceBit = window.Left * pixelBits;
        _bitCount = window.Width * pixelBits;
        _imageHeight = sampleSize.Height;
        RowCount = window.Height;
        RowLength = (_bitCount + 7) / 8;
        _sourceRow = memoryPool.Rent(PdfImageTileSelection.GetRowStride(samples, sampleSize.Width), memoryCategory);
        _row = memoryPool.Rent(RowLength, memoryCategory);

        try
        {
            decoder.BeginRows(samples, [window], observer);
        }
        catch
        {
            _row.Dispose();
            _sourceRow.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public int RowCount { get; }

    /// <inheritdoc />
    public int RowLength { get; }

    /// <inheritdoc />
    /// <remarks>
    /// Rows after the decoder's rows end read as zero.
    /// </remarks>
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        int row = _rowStart + rowIndex;
        Span<byte> sourceBytes = _sourceRow.Memory.Span;
        Span<byte> rowBytes = _row.Memory.Span;

        while (!_rowsEnded && _nextSourceRow <= row)
        {
            if (_decoder.TryReadRow(sourceBytes, _observer))
            {
                _nextSourceRow++;
            }
            else
            {
                _logger.LogWarning("Image rows ended at row {Row} of {Height} (Reference={Reference}).", _nextSourceRow, _imageHeight, _decoder.Image.Reference);
                _rowsEnded = true;
            }

            _observer.Notify();
        }

        if (_nextSourceRow == row + 1)
        {
            PdfImageRowBits.CopyBits(sourceBytes, _sourceBit, rowBytes, 0, _bitCount);
        }
        else
        {
            rowBytes.Clear();
        }

        if (_invertsSamples)
        {
            PdfImageRowBits.InvertBits(rowBytes);
        }

        return rowBytes;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _decoder.EndRows();
        _row.Dispose();
        _sourceRow.Dispose();
    }
}
