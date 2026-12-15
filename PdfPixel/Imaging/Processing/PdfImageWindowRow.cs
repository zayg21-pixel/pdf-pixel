using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// The row an image row reader hands out: the columns of its window packed from bit 0, rented from a memory pool until
/// <see cref="Dispose"/>, every bit complemented when the reader inverts its samples.
/// </summary>
internal sealed class PdfImageWindowRow : IDisposable
{
    private readonly bool _invertsSamples;
    private readonly int _pixelBits;
    private readonly PdfMemoryBlock _row;

    /// <summary>
    /// Initializes the row of <paramref name="window"/> of <paramref name="samples"/>, rented from
    /// <paramref name="memoryPool"/> in <paramref name="memoryCategory"/>.
    /// </summary>
    public PdfImageWindowRow(PdfImageSampleInfo samples, in PdfIntegerRectangle window, bool invertsSamples, PdfMemoryPool memoryPool, int memoryCategory)
    {
        _invertsSamples = invertsSamples;
        _pixelBits = samples.ComponentCount * samples.BitsPerComponent;
        ColumnStart = window.Left;
        ColumnEnd = window.Right;
        RowStart = window.Top;
        RowCount = window.Height;
        Length = samples.GetRowStride(window.Width);
        _row = memoryPool.Rent(Length, memoryCategory);
    }

    /// <summary>
    /// Gets the first sample column of the window.
    /// </summary>
    public int ColumnStart { get; }

    /// <summary>
    /// Gets the sample column after the last one of the window.
    /// </summary>
    public int ColumnEnd { get; }

    /// <summary>
    /// Gets the first sample row of the window.
    /// </summary>
    public int RowStart { get; }

    /// <summary>
    /// Gets the number of sample rows of the window.
    /// </summary>
    public int RowCount { get; }

    /// <summary>
    /// Gets the number of bytes of the row.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Copies the window's columns from <paramref name="columnStart"/> to <paramref name="columnEnd"/> out of
    /// <paramref name="source"/>, whose first byte holds sample column <paramref name="sourceColumnOrigin"/>.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public void CopyColumns(in ReadOnlySpan<byte> source, int sourceColumnOrigin, int columnStart, int columnEnd)
    {
        PdfImageRowBits.CopyBits(
            source,
            (columnStart - sourceColumnOrigin) * _pixelBits,
            _row.Memory.Span,
            (columnStart - ColumnStart) * _pixelBits,
            (columnEnd - columnStart) * _pixelBits);
    }

    /// <summary>
    /// Copies every column of the window out of <paramref name="source"/>, a whole row of samples.
    /// </summary>
    public void CopyWindow(in ReadOnlySpan<byte> source) => CopyColumns(source, 0, ColumnStart, ColumnEnd);

    /// <summary>
    /// Clears the window's columns from <paramref name="columnStart"/> to <paramref name="columnEnd"/>.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public void ClearColumns(int columnStart, int columnEnd)
        => PdfImageRowBits.ClearBits(_row.Memory.Span, (columnStart - ColumnStart) * _pixelBits, (columnEnd - columnStart) * _pixelBits);

    /// <summary>
    /// Clears every column of the window.
    /// </summary>
    public void ClearWindow() => _row.Memory.Span.Clear();

    /// <summary>
    /// Returns the row as written, every bit complemented when the reader inverts its samples, valid until it is written
    /// again.
    /// </summary>
    public ReadOnlySpan<byte> Complete()
    {
        Span<byte> row = _row.Memory.Span;

        if (_invertsSamples)
        {
            PdfImageRowBits.InvertBits(row);
        }

        return row;
    }

    /// <inheritdoc />
    public void Dispose() => _row.Dispose();
}
