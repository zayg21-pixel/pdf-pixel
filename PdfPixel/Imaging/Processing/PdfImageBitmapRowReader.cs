using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// Reads a window of samples held whole in memory, row by row, packed from bit 0, every bit complemented when the
/// reader inverts its samples.
/// </summary>
internal sealed class PdfImageBitmapRowReader : IPdfImageRowReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly int _rowStride;
    private readonly PdfImageWindowRow _row;

    /// <summary>
    /// Initializes a reader of <paramref name="window"/> of <paramref name="samples"/> held whole in
    /// <paramref name="data"/>, <paramref name="rowStride"/> bytes per row, its row rented from
    /// <paramref name="memoryPool"/> in <paramref name="memoryCategory"/> until <see cref="Dispose"/>.
    /// </summary>
    public PdfImageBitmapRowReader(
        in ReadOnlyMemory<byte> data,
        int rowStride,
        PdfImageSampleInfo samples,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        _data = data;
        _rowStride = rowStride;
        _row = new PdfImageWindowRow(samples, window, invertsSamples, memoryPool, memoryCategory);
    }

    /// <inheritdoc />
    public int RowCount => _row.RowCount;

    /// <inheritdoc />
    public int RowLength => _row.Length;

    /// <inheritdoc />
    public ReadOnlySpan<byte> ReadRow(int rowIndex)
    {
        _row.CopyWindow(_data.Span.Slice((_row.RowStart + rowIndex) * _rowStride, _rowStride));

        return _row.Complete();
    }

    /// <inheritdoc />
    public void Dispose() => _row.Dispose();
}
