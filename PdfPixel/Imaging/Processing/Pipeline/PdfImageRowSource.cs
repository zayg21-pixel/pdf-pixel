using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// The output rows of an image source: its sample rows run through its pipeline as far as asked, the last ones kept in a
/// ring of a fixed number of rows.
/// </summary>
public sealed class PdfImageRowSource : IPdfImageRowTarget, IDisposable
{
    private readonly PdfImageTileRowReader _reader;
    private readonly int _channelCount;
    private readonly int _outputWidth;
    private readonly int _keptRowCount;
    private readonly PdfMemoryBlock _rows;
    private readonly PdfMemoryBlock _zeroRow;
    private readonly PdfMemoryBlock _pipelineBuffer;
    private readonly PdfImageRowProcessingPipeline _pipeline;
    private int _firstKeptRow;

    /// <summary>
    /// Initializes the output rows of the <paramref name="sourceRowCount"/> sample rows from
    /// <paramref name="sourceRowStart"/> read by <paramref name="reader"/> through <paramref name="steps"/>, keeping at
    /// most <paramref name="keptRowCount"/> of them; its buffers are rented from <paramref name="memoryPool"/> in
    /// <paramref name="memoryCategory"/> until <see cref="Dispose"/>, which also disposes the reader.
    /// </summary>
    /// <param name="reader">The reader of the sample rows, owned by the source.</param>
    /// <param name="sourceRowStart">The first sample row read, in reading order.</param>
    /// <param name="sourceRowCount">The number of sample rows read.</param>
    /// <param name="gridHeight">The number of sample rows of the image.</param>
    /// <param name="readsBottomUp">Whether the sample rows are read from the bottom of the image up.</param>
    /// <param name="steps">The steps from the sample rows to float output rows.</param>
    /// <param name="channelCount">The number of channels of an output row.</param>
    /// <param name="outputWidth">The number of pixels of an output row.</param>
    /// <param name="keptRowCount">The number of output rows kept.</param>
    /// <param name="memoryPool">The pool the buffers are rented from.</param>
    /// <param name="memoryCategory">The category the buffers are rented in.</param>
    public PdfImageRowSource(
        PdfImageTileRowReader reader,
        int sourceRowStart,
        int sourceRowCount,
        int gridHeight,
        bool readsBottomUp,
        IPdfImageRowProcessingStep[] steps,
        int channelCount,
        int outputWidth,
        int keptRowCount,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (steps == null)
        {
            throw new ArgumentNullException(nameof(steps));
        }

        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _channelCount = channelCount;
        _outputWidth = outputWidth;
        _keptRowCount = keptRowCount;
        _rows = memoryPool.Rent(keptRowCount * RowBytes, memoryCategory);
        _zeroRow = memoryPool.Rent(RowBytes, memoryCategory);
        _zeroRow.Memory.Span.Clear();
        _pipelineBuffer = memoryPool.Rent(PdfImageRowProcessingPipeline.GetBufferLength(steps, reader.RowLength), memoryCategory);

        PdfImageRowWindow window = new(reader, sourceRowStart, sourceRowCount, gridHeight, readsBottomUp);
        _pipeline = new PdfImageRowProcessingPipeline(window, steps, this, _pipelineBuffer.Memory);
    }

    /// <summary>
    /// Gets the number of channels of an output row.
    /// </summary>
    public int ChannelCount => _channelCount;

    /// <inheritdoc />
    public int RowBytes => _channelCount * _outputWidth * sizeof(float);

    /// <summary>
    /// Prepares output row <paramref name="rowIndex"/> and returns it, as <see cref="GetOutputRow"/> does.
    /// </summary>
    public ReadOnlySpan<float> ReadOutputRow(int rowIndex)
    {
        PrepareOutputRows(rowIndex, rowIndex);

        return GetOutputRow(rowIndex);
    }

    /// <summary>
    /// Writes output rows until <paramref name="lastRow"/>, dropping rows before <paramref name="firstRow"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PrepareOutputRows(int firstRow, int lastRow)
    {
        _firstKeptRow = Math.Max(_firstKeptRow, firstRow);
        _pipeline.ProcessUntilRow(lastRow);
    }

    /// <summary>
    /// Returns a kept output row, valid until rows are prepared again; zeros when the pipeline ended before writing it.
    /// </summary>
    public ReadOnlySpan<float> GetOutputRow(int rowIndex)
    {
        if (rowIndex >= _pipeline.WrittenRowCount || rowIndex < _firstKeptRow)
        {
            return MemoryMarshal.Cast<byte, float>(_zeroRow.Memory.Span);
        }

        return MemoryMarshal.Cast<byte, float>(GetSlot(rowIndex));
    }

    /// <inheritdoc />
    public Span<byte> GetRow(int rowIndex)
    {
        if (rowIndex - _firstKeptRow >= _keptRowCount)
        {
            throw new InvalidOperationException($"Output row {rowIndex} does not fit the {_keptRowCount} rows kept from row {_firstKeptRow}.");
        }

        return GetSlot(rowIndex);
    }

    private Span<byte> GetSlot(int rowIndex) => _rows.Memory.Span.Slice((rowIndex % _keptRowCount) * RowBytes, RowBytes);

    /// <inheritdoc />
    public void Dispose()
    {
        _reader.Dispose();
        _pipelineBuffer.Dispose();
        _zeroRow.Dispose();
        _rows.Dispose();
    }
}
