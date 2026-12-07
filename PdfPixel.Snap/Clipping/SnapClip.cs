using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Clipping;

/// <summary>
/// An immutable clipping region (ISO 32000-2 10.7.4) stored as runs of pixels per row, each fully or partly inside.
/// </summary>
internal sealed class SnapClip : IDisposable
{
    private static readonly SnapClipRun[] FullRow = [new SnapClipRun(int.MinValue / 2, int.MaxValue, isFull: true, valueIndex: 0)];

    private readonly PdfMemoryBlock? _block;
    private readonly int _top;
    private readonly int _rowCount;
    private readonly int _valuesOffset;

    private SnapClip(in PdfIntegerRectangle bounds, PdfMemoryBlock? block, int top, int rowCount, int valuesOffset)
    {
        Bounds = bounds;
        _block = block;
        _top = top;
        _rowCount = rowCount;
        _valuesOffset = valuesOffset;
    }

    /// <summary>
    /// Gets the area outside of which the clip excludes every pixel.
    /// </summary>
    public PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets whether every pixel inside <see cref="Bounds"/> is fully inside the clip.
    /// </summary>
    public bool IsRectangle => _block == null;

    /// <summary>
    /// Returns the runs of row <paramref name="y"/>, none for a row outside <see cref="Bounds"/>.
    /// </summary>
    public SnapClipRow GetRow(int y)
    {
        if (y < Bounds.Top || y >= Bounds.Bottom)
        {
            return new SnapClipRow(y, Bounds.Left, Bounds.Right, ReadOnlySpan<SnapClipRun>.Empty, ReadOnlySpan<float>.Empty);
        }
        else if (_block == null)
        {
            return new SnapClipRow(y, Bounds.Left, Bounds.Right, FullRow, ReadOnlySpan<float>.Empty);
        }
        else
        {
            Span<byte> bytes = _block.Value.Memory.Span;
            int runsOffset = GetRunsOffset(_rowCount);
            ReadOnlySpan<int> rowStarts = MemoryMarshal.Cast<byte, int>(bytes.Slice(0, runsOffset));
            int start = rowStarts[y - _top];
            int end = rowStarts[y - _top + 1];
            int runSize = Unsafe.SizeOf<SnapClipRun>();
            ReadOnlySpan<SnapClipRun> runs = MemoryMarshal.Cast<byte, SnapClipRun>(bytes.Slice(runsOffset + (start * runSize), (end - start) * runSize));

            return new SnapClipRow(y, Bounds.Left, Bounds.Right, runs, MemoryMarshal.Cast<byte, float>(bytes.Slice(_valuesOffset)));
        }
    }

    /// <summary>
    /// Returns the region inside both the rectangle clip <paramref name="current"/> and the whole-pixel
    /// <paramref name="rectangle"/>.
    /// </summary>
    public static SnapClip IntersectRectangle(SnapClip current, in PdfIntegerRectangle rectangle)
        => CreateRectangle(Normalize(PdfIntegerRectangle.Intersect(current.Bounds, rectangle)));

    /// <summary>
    /// Returns the region inside both <paramref name="current"/> and the coverage of <paramref name="source"/>, which
    /// produces no row outside the bounds of <paramref name="current"/>, stored in a block rented from
    /// <paramref name="memoryPool"/>.
    /// </summary>
    public static SnapClip Intersect<TSource>(SnapClip current, TSource source, PdfMemoryPool memoryPool)
        where TSource : ISnapCoverageSource
    {
        using PdfMemoryBlock row = memoryPool.Rent(SnapClipRuns.GetRowLength(current.Bounds.Width), (int)PdfSnapMemoryCategory.Rasterization);
        SnapClipBuilder builder = new(current, row.Memory, memoryPool);
        source.Rasterize(ref builder);

        return builder.ToClip();
    }

    /// <summary>
    /// Returns a clip that is fully inside over <paramref name="bounds"/>.
    /// </summary>
    public static SnapClip CreateRectangle(in PdfIntegerRectangle bounds) => new(bounds, null, bounds.Top, 0, 0);

    /// <summary>
    /// Returns a clip made of runs per row, owning <paramref name="block"/>: it holds where each of the
    /// <paramref name="rowCount"/> rows from row <paramref name="top"/> starts in the runs, followed by the end of the
    /// last row, then the runs from <see cref="GetRunsOffset"/>, then from <paramref name="valuesOffset"/> the values
    /// the partial runs index.
    /// </summary>
    public static SnapClip FromRows(in PdfIntegerRectangle bounds, in PdfMemoryBlock block, int top, int rowCount, int valuesOffset)
        => new(bounds, block, top, rowCount, valuesOffset);

    /// <summary>
    /// Returns where the runs start in the block of a clip of <paramref name="rowCount"/> rows, past the row starts.
    /// </summary>
    public static int GetRunsOffset(int rowCount) => (rowCount + 1) * sizeof(int);

    private static PdfIntegerRectangle Normalize(in PdfIntegerRectangle bounds)
    {
        if (bounds.Width > 0 && bounds.Height > 0)
        {
            return bounds;
        }
        else
        {
            return PdfIntegerRectangle.Empty;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _block?.Dispose();
}
