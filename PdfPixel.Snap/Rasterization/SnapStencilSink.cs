using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Collects the coverage rows of a shape into a <see cref="SnapStencil"/>, in working memory laid out as the stencil is
/// with room for every run a shape within its bounds can have.
/// </summary>
internal struct SnapStencilSink : ISnapCoverageSink
{
    private readonly PdfIntegerRectangle _bounds;
    private readonly PdfMemoryBlock _working;
    private readonly int _valuesOffset;
    private readonly int _runsOffset;
    private int _runCount;
    private int _nextRow;

    /// <summary>
    /// Initializes a sink for the pixels of <paramref name="bounds"/>, relative to the whole pixel the shape's origin
    /// is placed in, collecting into <paramref name="working"/> of <see cref="GetWorkingLength"/> bytes.
    /// </summary>
    public SnapStencilSink(in PdfIntegerRectangle bounds, in PdfMemoryBlock working)
    {
        _bounds = bounds;
        _working = working;
        _valuesOffset = (bounds.Height + 1) * sizeof(int);
        _runsOffset = _valuesOffset + (bounds.Width * bounds.Height * sizeof(float));
        _runCount = 0;
        _nextRow = 0;
    }

    /// <summary>
    /// Returns the bytes of working memory collecting a shape within <paramref name="bounds"/> takes: a run per pixel
    /// at most.
    /// </summary>
    public static int GetWorkingLength(in PdfIntegerRectangle bounds)
        => SnapStencil.GetLength(bounds.Width, bounds.Height, bounds.Width * bounds.Height);

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void AddRow(in SnapCoverageRow row)
    {
        int stencilRow = row.Y - _bounds.Top;
        StartRowsUpTo(stencilRow);

        Span<byte> bytes = _working.Span;
        Span<float> values = MemoryMarshal.Cast<byte, float>(bytes.Slice(_valuesOffset, _runsOffset - _valuesOffset));
        Span<SnapCoverageRun> runs = MemoryMarshal.Cast<byte, SnapCoverageRun>(bytes.Slice(_runsOffset));

        foreach (SnapCoverageRun run in row.Runs)
        {
            int column = run.Left - _bounds.Left;
            runs[_runCount] = new SnapCoverageRun(column, run.Count, run.IsFull);
            _runCount++;

            if (!run.IsFull)
            {
                row.Values.Slice(run.Left - row.Left, run.Count).CopyTo(values.Slice((stencilRow * _bounds.Width) + column, run.Count));
            }
        }
    }

    /// <summary>
    /// Returns the stencil of the rows added, copied into a block rented from <paramref name="memoryPool"/> for
    /// <paramref name="category"/>.
    /// </summary>
    public SnapStencil ToStencil(PdfMemoryPool memoryPool, int category)
    {
        StartRowsUpTo(_bounds.Height);

        int length = SnapStencil.GetLength(_bounds.Width, _bounds.Height, _runCount);
        PdfMemoryBlock block = memoryPool.Rent(length, category);
        _working.Span.Slice(0, length).CopyTo(block.Span);

        return new SnapStencil(_bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, block);
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void StartRowsUpTo(int row)
    {
        Span<int> rowRunStarts = MemoryMarshal.Cast<byte, int>(_working.Span.Slice(0, _valuesOffset));

        while (_nextRow <= row)
        {
            rowRunStarts[_nextRow] = _runCount;
            _nextRow++;
        }
    }
}
