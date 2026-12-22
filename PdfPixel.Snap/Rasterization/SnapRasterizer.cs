using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Scan converts outlines into coverage rows, top to bottom, holding only the current row, by area coverage or point
/// sampling. Its edge list and working memory are rented from a memory pool, kept for the next outline and returned when
/// the rasterizer is disposed.
/// </summary>
internal sealed partial class SnapRasterizer : IDisposable
{
    private readonly PdfMemoryPool _memoryPool;
    private readonly SnapEdgeList _outline;
    private PdfMemoryBlock? _working;
    private int _edgesOffset;
    private int _edgesLength;
    private int _activeEdgesOffset;
    private int _activeEdgesLength;
    private int _rowEndsOffset;
    private int _rowEndsLength;
    private int _runsOffset;
    private int _runsLength;
    private int _accumulationOffset;
    private int _accumulationLength;
    private int _coverageOffset;
    private int _coverageLength;
    private int _crossingPositionsOffset;
    private int _crossingPositionsLength;
    private int _touchedLeft;
    private int _touchedRight;

    /// <summary>
    /// Initializes a rasterizer renting its edge list and working memory from <paramref name="memoryPool"/>.
    /// </summary>
    public SnapRasterizer(PdfMemoryPool memoryPool)
    {
        _memoryPool = memoryPool;
        _outline = new SnapEdgeList(memoryPool);
    }

    /// <summary>
    /// Returns the rasterizer's edge list, emptied, for the next outline; it holds the edges until the next call.
    /// </summary>
    public SnapEdgeList StartOutline()
    {
        _outline.Clear();

        return _outline;
    }

    /// <summary>
    /// Returns the bytes of working memory rasterizing up to <paramref name="edgeCount"/> edges within
    /// <paramref name="bounds"/> takes.
    /// </summary>
    private static int GetWorkingLength(int edgeCount, in PdfIntegerRectangle bounds, bool areaCoverage)
    {
        int width = bounds.Width;
        int rowLength;

        if (areaCoverage)
        {
            rowLength = ((width + 2) + width) * sizeof(float);
        }
        else
        {
            rowLength = edgeCount * sizeof(float);
        }

        return (edgeCount * (Unsafe.SizeOf<PreparedEdge>() + sizeof(int)))
            + ((bounds.Height + 1) * sizeof(int))
            + (width * Unsafe.SizeOf<SnapCoverageRun>())
            + rowLength;
    }

    /// <summary>
    /// Writes the coverage of <paramref name="edges"/> within <paramref name="limits"/> to <paramref name="sink"/>.
    /// </summary>
    public void Rasterize<TSink>(SnapEdgeList edges, PdfPathFillType fillType, bool areaCoverage, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        PdfIntegerRectangle? bounds = GetBounds(edges, limits);

        if (bounds == null)
        {
            return;
        }

        EnsureWorkingMemory(GetWorkingLength(edges.Edges.Length, bounds.Value, areaCoverage));
        RasterizeWithin(edges.Edges, fillType, areaCoverage, bounds.Value, ref sink);
    }

    /// <summary>
    /// Keeps working memory at least <paramref name="length"/> bytes long, renting a block at least twice as large when
    /// the kept one is too small.
    /// </summary>
    private void EnsureWorkingMemory(int length)
    {
        if (_working == null || _working.Value.Length < length)
        {
            int capacity = length;

            if (_working != null)
            {
                capacity = Math.Max(length, _working.Value.Length * 2);
                _working.Value.Dispose();
            }

            _working = _memoryPool.Rent(capacity, (int)PdfSnapMemoryCategory.Rasterization);
        }
    }

    /// <summary>
    /// Returns <paramref name="length"/> bytes of the working memory from <paramref name="offset"/>.
    /// </summary>
    private Span<byte> GetWorkingBytes(int offset, int length) => _working.GetValueOrDefault().Segment.AsSpan(offset, length);

    /// <summary>
    /// Returns the pixels of <paramref name="limits"/> the edges reach, or <see langword="null"/> when there are none.
    /// </summary>
    private static PdfIntegerRectangle? GetBounds(SnapEdgeList edges, in PdfIntegerRectangle limits)
    {
        if (edges.Edges.Length == 0)
        {
            return null;
        }

        PdfIntegerRectangle edgeBounds = PdfSnapGrid.RoundOut(new PdfRectangle(edges.MinX, edges.MinY, edges.MaxX, edges.MaxY));
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(edgeBounds, limits);

        if (!bounds.HasArea)
        {
            return null;
        }

        return bounds;
    }

    private void RasterizeWithin<TSink>(in ReadOnlySpan<SnapEdge> edgeSpan, PdfPathFillType fillType, bool areaCoverage, in PdfIntegerRectangle bounds, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        int edgeCount = edgeSpan.Length;
        int width = bounds.Width;

        _edgesLength = edgeCount * Unsafe.SizeOf<PreparedEdge>();
        _activeEdgesLength = edgeCount * sizeof(int);
        _rowEndsLength = (bounds.Height + 1) * sizeof(int);
        _runsLength = width * Unsafe.SizeOf<SnapCoverageRun>();
        _accumulationLength = 0;
        _coverageLength = 0;
        _crossingPositionsLength = 0;

        if (areaCoverage)
        {
            _accumulationLength = (width + 2) * sizeof(float);
            _coverageLength = width * sizeof(float);
        }
        else
        {
            _crossingPositionsLength = edgeCount * sizeof(float);
        }

        _edgesOffset = 0;
        _activeEdgesOffset = _edgesOffset + _edgesLength;
        _rowEndsOffset = _activeEdgesOffset + _activeEdgesLength;
        _runsOffset = _rowEndsOffset + _rowEndsLength;
        _accumulationOffset = _runsOffset + _runsLength;
        _coverageOffset = _accumulationOffset + _accumulationLength;
        _crossingPositionsOffset = _coverageOffset + _coverageLength;

        PrepareEdges(edgeSpan, bounds, areaCoverage);

        if (areaCoverage)
        {
            GetWorkingBytes(_accumulationOffset, _accumulationLength).Clear();
            RasterizeArea(fillType, bounds, ref sink);
        }
        else
        {
            RasterizePoints(fillType, bounds, ref sink);
        }
    }

    /// <summary>
    /// Returns the first row of <paramref name="bounds"/> an edge whose top is <paramref name="top"/> takes part in, or
    /// <see langword="null"/> when it takes part in none: with area coverage the row its top lies in, with point sampling
    /// the row of the first pixel center at or below its top.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int? GetFirstRow(float top, in PdfIntegerRectangle bounds, bool areaCoverage)
    {
        if (areaCoverage)
        {
            if (top >= bounds.Bottom)
            {
                return null;
            }

            return (top < bounds.Top) ? bounds.Top : (int)Math.Floor(top);
        }
        else
        {
            if (top > bounds.Bottom - 0.5f)
            {
                return null;
            }

            return (top - 0.5f <= bounds.Top) ? bounds.Top : (int)Math.Ceiling(top - 0.5f);
        }
    }

    /// <summary>
    /// Prepares the edges that take part in a row of <paramref name="bounds"/>, grouped by their first row:
    /// The row ends of the working memory hold, per row from the top of <paramref name="bounds"/>, where the group of that row ends.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void PrepareEdges(in ReadOnlySpan<SnapEdge> edges, in PdfIntegerRectangle bounds, bool areaCoverage)
    {
        int edgeCount = edges.Length;
        int height = bounds.Height;
        Span<int> rowEndValues = MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_rowEndsOffset, _rowEndsLength));

        rowEndValues.Clear();

        int top = bounds.Top;
        int left = bounds.Left;
        ref SnapEdge firstEdge = ref MemoryMarshal.GetReference(edges);
        ref int rowEnds = ref MemoryMarshal.GetReference(rowEndValues);
        ref PreparedEdge preparedEdges = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PreparedEdge>(GetWorkingBytes(_edgesOffset, _edgesLength)));
        ref SnapEdge edge = ref firstEdge;

        for (int index = 0; index < edgeCount; index++)
        {
            int? firstRow = GetFirstRow(Math.Min(edge.StartY, edge.EndY), bounds, areaCoverage);

            if (firstRow != null)
            {
                Unsafe.Add(ref rowEnds, firstRow.Value - top + 1)++;
            }

            edge = ref Unsafe.Add(ref edge, 1);
        }

        ref int rowEnd = ref Unsafe.Add(ref rowEnds, 1);

        for (int row = 1; row <= height; row++)
        {
            rowEnd += Unsafe.Add(ref rowEnd, -1);
            rowEnd = ref Unsafe.Add(ref rowEnd, 1);
        }

        edge = ref firstEdge;

        for (int index = 0; index < edgeCount; index++)
        {
            int? firstRow = GetFirstRow(Math.Min(edge.StartY, edge.EndY), bounds, areaCoverage);

            if (firstRow != null)
            {
                ref int position = ref Unsafe.Add(ref rowEnds, firstRow.Value - top);
                Unsafe.Add(ref preparedEdges, position) = new PreparedEdge(edge, left);
                position++;
            }

            edge = ref Unsafe.Add(ref edge, 1);
        }
    }

    /// <summary>
    /// Returns the edge list and the working memory to the pool.
    /// </summary>
    public void Dispose()
    {
        _outline.Dispose();
        _working?.Dispose();
        _working = null;
    }

    /// <summary>
    /// An edge oriented top to bottom, its columns counted from the left of the rasterized area.
    /// </summary>
    private readonly struct PreparedEdge
    {
        private readonly float _topX;
        private readonly float _slope;
        private readonly float _minimumX;
        private readonly float _maximumX;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public PreparedEdge(in SnapEdge edge, int left)
        {
            bool isDownward = edge.EndY > edge.StartY;
            float topX = (isDownward ? edge.StartX : edge.EndX) - left;
            float bottomX = (isDownward ? edge.EndX : edge.StartX) - left;

            Top = Math.Min(edge.StartY, edge.EndY);
            Bottom = Math.Max(edge.StartY, edge.EndY);
            Direction = isDownward ? 1 : -1;
            _topX = topX;
            _slope = (bottomX - topX) / (Bottom - Top);
            _minimumX = Math.Min(topX, bottomX);
            _maximumX = Math.Max(topX, bottomX);
        }

        public float Top { get; }

        public float Bottom { get; }

        /// <summary>
        /// Gets the winding the edge adds: 1 drawn downward, −1 drawn upward.
        /// </summary>
        public float Direction { get; }

        /// <summary>
        /// Returns where the edge crosses height <paramref name="y"/>, clamped between its ends.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetX(float y) => Math.Max(_minimumX, Math.Min(_maximumX, _topX + ((y - Top) * _slope)));
    }
}
