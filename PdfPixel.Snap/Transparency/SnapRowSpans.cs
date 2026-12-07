using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The pixels painted in a layer, as one span per row from its first painted pixel to past its last, and the rectangle
/// enclosing them; a row with nothing painted has no span.
/// </summary>
internal sealed class SnapRowSpans : IDisposable
{
    private readonly int _top;
    private readonly int _rowCount;
    private readonly PdfMemoryBlock _block;
    private PdfIntegerRectangle _bounds;

    /// <summary>
    /// Initializes spans for the rows of <paramref name="layerBounds"/>, none painted, rented from
    /// <paramref name="memoryPool"/>.
    /// </summary>
    public SnapRowSpans(in PdfIntegerRectangle layerBounds, PdfMemoryPool memoryPool)
    {
        _top = layerBounds.Top;
        _rowCount = layerBounds.Height;
        _block = memoryPool.Rent(_rowCount * Unsafe.SizeOf<RowSpan>(), (int)PdfSnapMemoryCategory.Layers);
        _block.Memory.Span.Clear();
        _bounds = PdfIntegerRectangle.Empty;
    }

    /// <summary>
    /// Gets the rectangle enclosing every span.
    /// </summary>
    public PdfIntegerRectangle Bounds => _bounds;

    /// <summary>
    /// Widens the span of row <paramref name="y"/> over the pixels from <paramref name="left"/> to before
    /// <paramref name="right"/>.
    /// </summary>
    public void Add(int y, int left, int right)
    {
        ref RowSpan span = ref GetSpans()[y - _top];

        if (span.Right <= span.Left)
        {
            span.Left = left;
            span.Right = right;
        }
        else
        {
            span.Left = Math.Min(span.Left, left);
            span.Right = Math.Max(span.Right, right);
        }

        _bounds = Widen(_bounds, y, left, right);
    }

    /// <summary>
    /// Widens the span of every row of <paramref name="region"/> over its columns.
    /// </summary>
    public void Add(in PdfIntegerRectangle region)
    {
        for (int y = region.Top; y < region.Bottom; y++)
        {
            Add(y, region.Left, region.Right);
        }
    }

    /// <summary>
    /// Returns the span of row <paramref name="y"/> as a rectangle one row high, or <see cref="PdfIntegerRectangle.Empty"/>
    /// when nothing on the row is painted.
    /// </summary>
    public PdfIntegerRectangle GetRow(int y)
    {
        int row = y - _top;

        if (row < 0 || row >= _rowCount)
        {
            return PdfIntegerRectangle.Empty;
        }

        RowSpan span = GetSpans()[row];

        if (span.Right <= span.Left)
        {
            return PdfIntegerRectangle.Empty;
        }
        else
        {
            return new PdfIntegerRectangle(span.Left, y, span.Right, y + 1);
        }
    }

    private Span<RowSpan> GetSpans() => MemoryMarshal.Cast<byte, RowSpan>(_block.Memory.Span).Slice(0, _rowCount);

    private static PdfIntegerRectangle Widen(in PdfIntegerRectangle bounds, int y, int left, int right)
    {
        if (bounds.IsEmpty)
        {
            return new PdfIntegerRectangle(left, y, right, y + 1);
        }
        else if (left < bounds.Left || right > bounds.Right || y < bounds.Top || y >= bounds.Bottom)
        {
            return new PdfIntegerRectangle(
                Math.Min(left, bounds.Left),
                Math.Min(y, bounds.Top),
                Math.Max(right, bounds.Right),
                Math.Max(y + 1, bounds.Bottom));
        }
        else
        {
            return bounds;
        }
    }

    /// <summary>
    /// The painted pixels of one row, from <see cref="Left"/> to before <see cref="Right"/>; none when
    /// <see cref="Right"/> is not past <see cref="Left"/>.
    /// </summary>
    private struct RowSpan
    {
        public int Left;
        public int Right;
    }

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}
