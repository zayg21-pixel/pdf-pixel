using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The pixels painted in a layer and those its own elements painted, each as one span per row from its first pixel to
/// past its last, and the rectangles enclosing them; a row with nothing painted has no span.
/// </summary>
internal sealed class SnapRowSpans : IDisposable
{
    private readonly int _top;
    private readonly int _rowCount;
    private readonly PdfMemoryBlock _block;
    private PdfIntegerRectangle _paintedBounds;
    private PdfIntegerRectangle _elementBounds;

    /// <summary>
    /// Initializes spans for the rows of <paramref name="layerBounds"/>, none painted, rented from
    /// <paramref name="memoryPool"/>.
    /// </summary>
    public SnapRowSpans(in PdfIntegerRectangle layerBounds, PdfMemoryPool memoryPool)
    {
        _top = layerBounds.Top;
        _rowCount = layerBounds.Height;
        _block = memoryPool.Rent(_rowCount * Unsafe.SizeOf<RowSpans>(), (int)PdfSnapMemoryCategory.Layers);
        _block.Span.Clear();
        _paintedBounds = PdfIntegerRectangle.Empty;
        _elementBounds = PdfIntegerRectangle.Empty;
    }

    /// <summary>
    /// Gets the rectangle enclosing every painted span.
    /// </summary>
    public PdfIntegerRectangle PaintedBounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _paintedBounds;
    }

    /// <summary>
    /// Gets the rectangle enclosing every span the layer's own elements painted.
    /// </summary>
    public PdfIntegerRectangle ElementBounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _elementBounds;
    }

    /// <summary>
    /// Widens the painted and element spans of row <paramref name="y"/> over the pixels from <paramref name="left"/> to
    /// before <paramref name="right"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(int y, int left, int right)
    {
        ref RowSpans spans = ref GetSpans()[y - _top];

        Widen(ref spans.PaintedLeft, ref spans.PaintedRight, left, right);
        Widen(ref spans.ElementLeft, ref spans.ElementRight, left, right);
        _paintedBounds = Widen(_paintedBounds, y, left, right);
        _elementBounds = Widen(_elementBounds, y, left, right);
    }

    /// <summary>
    /// Widens the painted and element spans of every row of <paramref name="region"/> over its columns.
    /// </summary>
    public void Add(in PdfIntegerRectangle region)
    {
        for (int y = region.Top; y < region.Bottom; y++)
        {
            Add(y, region.Left, region.Right);
        }
    }

    /// <summary>
    /// Widens the painted span alone of every row of <paramref name="region"/> over its columns.
    /// </summary>
    public void AddPainted(in PdfIntegerRectangle region)
    {
        Span<RowSpans> spans = GetSpans();

        for (int y = region.Top; y < region.Bottom; y++)
        {
            ref RowSpans rowSpans = ref spans[y - _top];

            Widen(ref rowSpans.PaintedLeft, ref rowSpans.PaintedRight, region.Left, region.Right);
            _paintedBounds = Widen(_paintedBounds, y, region.Left, region.Right);
        }
    }

    /// <summary>
    /// Returns the painted span of row <paramref name="y"/> as a rectangle one row high, or
    /// <see cref="PdfIntegerRectangle.Empty"/> when nothing on the row is painted.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfIntegerRectangle GetPaintedRow(int y)
    {
        int row = y - _top;

        if (row < 0 || row >= _rowCount)
        {
            return PdfIntegerRectangle.Empty;
        }

        RowSpans spans = GetSpans()[row];

        return GetRow(spans.PaintedLeft, spans.PaintedRight, y);
    }

    /// <summary>
    /// Returns the span the layer's own elements painted on row <paramref name="y"/> as a rectangle one row high, or
    /// <see cref="PdfIntegerRectangle.Empty"/> when they painted nothing on the row.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfIntegerRectangle GetElementRow(int y)
    {
        int row = y - _top;

        if (row < 0 || row >= _rowCount)
        {
            return PdfIntegerRectangle.Empty;
        }

        RowSpans spans = GetSpans()[row];

        return GetRow(spans.ElementLeft, spans.ElementRight, y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<RowSpans> GetSpans() => MemoryMarshal.Cast<byte, RowSpans>(_block.Span).Slice(0, _rowCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Widen(ref int spanLeft, ref int spanRight, int left, int right)
    {
        if (spanRight <= spanLeft)
        {
            spanLeft = left;
            spanRight = right;
        }
        else
        {
            spanLeft = Math.Min(spanLeft, left);
            spanRight = Math.Max(spanRight, right);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static PdfIntegerRectangle GetRow(int left, int right, int y)
    {
        if (right <= left)
        {
            return PdfIntegerRectangle.Empty;
        }
        else
        {
            return new PdfIntegerRectangle(left, y, right, y + 1);
        }
    }

    /// <summary>
    /// The spans of one row: the painted pixels from <see cref="PaintedLeft"/> to before <see cref="PaintedRight"/>, and
    /// those the layer's own elements painted from <see cref="ElementLeft"/> to before <see cref="ElementRight"/>; a span
    /// is empty when its right is not past its left.
    /// </summary>
    private struct RowSpans
    {
        public int PaintedLeft;
        public int PaintedRight;
        public int ElementLeft;
        public int ElementRight;
    }

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}
