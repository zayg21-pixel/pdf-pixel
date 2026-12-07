using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Clipping;

/// <summary>
/// Builds a clip by intersecting an outline's coverage rows with the current clip: rows the outline misses are empty.
/// </summary>
internal struct SnapClipBuilder : ISnapCoverageSink
{
    private const int MinimumCapacity = 16;
    private const int CapacityPerRow = 4;

    private readonly SnapClip _current;
    private readonly Memory<byte> _row;
    private readonly PdfIntegerRectangle _limits;
    private readonly PdfMemoryPool _memoryPool;
    private readonly int _runsOffset;
    private PdfMemoryBlock _block;
    private int _valuesOffset;
    private int _runCapacity;
    private int _valueCapacity;
    private int _runCount;
    private int _valueCount;
    private int _nextY;
    private int _left;
    private int _top;
    private int _right;
    private int _bottom;

    /// <summary>
    /// Initializes a builder intersecting with <paramref name="current"/>, merging each row in <paramref name="row"/>,
    /// of <see cref="SnapClipRuns.GetRowLength"/> bytes for the width of <paramref name="current"/>, storing the clip
    /// in a block rented from <paramref name="memoryPool"/>.
    /// </summary>
    public SnapClipBuilder(SnapClip current, in Memory<byte> row, PdfMemoryPool memoryPool)
    {
        _current = current;
        _row = row;
        _limits = current.Bounds;
        _memoryPool = memoryPool;
        _runsOffset = SnapClip.GetRunsOffset(_limits.Height);
        _runCapacity = Math.Max(MinimumCapacity, _limits.Height * CapacityPerRow);
        _valueCapacity = Math.Max(MinimumCapacity, _limits.Height * CapacityPerRow);
        _valuesOffset = _runsOffset + (_runCapacity * Unsafe.SizeOf<SnapClipRun>());
        _block = memoryPool.Rent(_valuesOffset + (_valueCapacity * sizeof(float)), (int)PdfSnapMemoryCategory.Rasterization);
        _runCount = 0;
        _valueCount = 0;
        _nextY = _limits.Top;
        _left = int.MaxValue;
        _top = int.MaxValue;
        _right = int.MinValue;
        _bottom = int.MinValue;
    }

    /// <inheritdoc />
    public void AddRow(in SnapCoverageRow row)
    {
        AddRowsUntil(row.Y);

        AppendRow(SnapClipRuns.Intersect(row, _current.GetRow(row.Y), _row, _limits.Width));

        _nextY = row.Y + 1;
    }

    /// <summary>
    /// Completes the rows the outline did not reach and returns the clip, which owns the block the builder rented.
    /// </summary>
    public SnapClip ToClip()
    {
        AddRowsUntil(_limits.Bottom);
        GetRowStarts()[_limits.Height] = _runCount;

        if (_runCount == 0)
        {
            _block.Dispose();

            return SnapClip.CreateRectangle(PdfIntegerRectangle.Empty);
        }
        else
        {
            PdfIntegerRectangle bounds = new(_left, _top, _right, _bottom);

            return SnapClip.FromRows(bounds, _block, _limits.Top, _limits.Height, _valuesOffset);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void AddRowsUntil(int y)
    {
        Span<int> rowStarts = GetRowStarts();

        for (int rowY = _nextY; rowY < y; rowY++)
        {
            rowStarts[rowY - _limits.Top] = _runCount;
        }

        _nextY = Math.Max(_nextY, y);
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void AppendRow(in SnapCoverageRow row)
    {
        GetRowStarts()[row.Y - _limits.Top] = _runCount;

        int runCount = _runCount + row.Runs.Length;
        int valueCount = _valueCount + GetPartialPixelCount(row);

        if (runCount > _runCapacity || valueCount > _valueCapacity)
        {
            Grow(runCount, valueCount);
        }

        Span<SnapClipRun> runs = GetRuns();
        Span<float> values = GetValues();

        foreach (SnapCoverageRun run in row.Runs)
        {
            if (run.IsFull)
            {
                runs[_runCount] = new SnapClipRun(run.Left, run.Count, isFull: true, valueIndex: 0);
            }
            else
            {
                runs[_runCount] = new SnapClipRun(run.Left, run.Count, isFull: false, _valueCount);
                row.Values.Slice(run.Left - row.Left, run.Count).CopyTo(values.Slice(_valueCount));
                _valueCount += run.Count;
            }

            _runCount++;
            _left = Math.Min(_left, run.Left);
            _right = Math.Max(_right, run.Left + run.Count);
        }

        if (row.Runs.Length > 0)
        {
            _top = Math.Min(_top, row.Y);
            _bottom = Math.Max(_bottom, row.Y + 1);
        }
    }

    /// <summary>
    /// Moves the clip into a block holding at least <paramref name="runCount"/> runs and <paramref name="valueCount"/>
    /// values, doubling what no longer fits.
    /// </summary>
    private void Grow(int runCount, int valueCount)
    {
        int runCapacity = _runCapacity;
        int valueCapacity = _valueCapacity;

        if (runCount > _runCapacity)
        {
            runCapacity = Math.Max(runCount, _runCapacity * 2);
        }

        if (valueCount > _valueCapacity)
        {
            valueCapacity = Math.Max(valueCount, _valueCapacity * 2);
        }

        int valuesOffset = _runsOffset + (runCapacity * Unsafe.SizeOf<SnapClipRun>());
        PdfMemoryBlock block = _memoryPool.Rent(valuesOffset + (valueCapacity * sizeof(float)), (int)PdfSnapMemoryCategory.Rasterization);
        Span<byte> source = _block.Memory.Span;
        Span<byte> target = block.Memory.Span;
        int runsEnd = _runsOffset + (_runCount * Unsafe.SizeOf<SnapClipRun>());

        source.Slice(0, runsEnd).CopyTo(target);
        source.Slice(_valuesOffset, _valueCount * sizeof(float)).CopyTo(target.Slice(valuesOffset));
        _block.Dispose();

        _block = block;
        _valuesOffset = valuesOffset;
        _runCapacity = runCapacity;
        _valueCapacity = valueCapacity;
    }

    private readonly Span<int> GetRowStarts() => MemoryMarshal.Cast<byte, int>(_block.Memory.Span.Slice(0, _runsOffset));

    private readonly Span<SnapClipRun> GetRuns()
        => MemoryMarshal.Cast<byte, SnapClipRun>(_block.Memory.Span.Slice(_runsOffset, _runCapacity * Unsafe.SizeOf<SnapClipRun>()));

    private readonly Span<float> GetValues() => MemoryMarshal.Cast<byte, float>(_block.Memory.Span.Slice(_valuesOffset, _valueCapacity * sizeof(float)));

    /// <summary>
    /// Returns the number of pixels of the partial runs of <paramref name="row"/>, each of which keeps a value.
    /// </summary>
    private static int GetPartialPixelCount(in SnapCoverageRow row)
    {
        int count = 0;

        foreach (SnapCoverageRun run in row.Runs)
        {
            if (!run.IsFull)
            {
                count += run.Count;
            }
        }

        return count;
    }
}
