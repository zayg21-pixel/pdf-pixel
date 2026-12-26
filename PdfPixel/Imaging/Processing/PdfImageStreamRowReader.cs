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
    private readonly IPdfExecutionObserver _observer;
    private readonly ILogger _logger;
    private readonly int _imageHeight;
    private readonly PdfMemoryBlock _sourceRow;
    private readonly PdfImageWindowRow _row;
    private int _nextSourceRow;
    private bool _rowsEnded;

    /// <summary>
    /// Initializes a reader of <paramref name="window"/> of the rows <paramref name="decoder"/> decodes as
    /// <paramref name="samples"/>, its rows rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until <see cref="Dispose"/>.
    /// </summary>
    /// <param name="decoder">The decoder whose rows are read.</param>
    /// <param name="samples">The samples the decoder selected.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="loggerFactory">The factory of the reader's logger.</param>
    /// <param name="observer">Observer notified as rows are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the rows are rented from.</param>
    /// <param name="memoryCategory">The category the rows are rented in.</param>
    public PdfImageStreamRowReader(
        PdfRowImageDecoder decoder,
        PdfImageSampleInfo samples,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        ILoggerFactory loggerFactory,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        _decoder = decoder;
        _observer = observer;
        _logger = loggerFactory.CreateLogger<PdfImageStreamRowReader>();
        _imageHeight = samples.Size.Height;
        _sourceRow = memoryPool.Rent(samples.GetRowStride(samples.Size.Width), memoryCategory);
        _row = new PdfImageWindowRow(samples, window, invertsSamples, memoryPool, memoryCategory);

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
    public int RowCount => _row.RowCount;

    /// <inheritdoc />
    public int RowLength => _row.Length;

    /// <inheritdoc />
    /// <remarks>
    /// Rows after the decoder's rows end read as zero.
    /// </remarks>
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        int row = _row.RowStart + rowIndex;
        Span<byte> sourceBytes = _sourceRow.Span;

        while (!_rowsEnded && _nextSourceRow <= row)
        {
            if (_decoder.TryReadRow(sourceBytes, _observer))
            {
                _nextSourceRow++;
            }
            else
            {
                _logger.LogWarning("Image rows ended at row {Row} of {Height} ({Decoder}).", _nextSourceRow, _imageHeight, _decoder);
                _rowsEnded = true;
            }

            _observer.Notify();
        }

        if (_nextSourceRow == row + 1)
        {
            _row.CopyWindow(sourceBytes);
        }
        else
        {
            _row.ClearWindow();
        }

        return _row.Complete();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _decoder.EndRows();
        _row.Dispose();
        _sourceRow.Dispose();
    }
}
