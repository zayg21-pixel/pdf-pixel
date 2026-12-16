using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Scan converts outlines into coverage rows, top to bottom, holding only the current row. Area coverage accumulates
/// the signed area each edge sweeps across the row (as FreeType's smooth rasterizer); point sampling covers the pixels
/// whose centers are inside, so abutting shapes share an edge with neither gap nor overlap. Its edge list and working
/// memory are rented from a memory pool, kept for the next outline and returned when the rasterizer is disposed.
/// </summary>
internal sealed class SnapRasterizer : IDisposable
{
    // Coverage within half an 8-bit output level of 0 or 1 is indistinguishable from it in the output, and counts as
    // that, so that the inside of an outline is a full run despite rounding in the accumulated area.
    private const float EmptyCoverage = 0.5f / 255;
    private const float FullCoverage = 1 - (0.5f / 255);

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

        if (bounds.Width <= 0 || bounds.Height <= 0)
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
    /// Writes one full run per row of the whole-pixel <paramref name="rectangle"/> within <paramref name="limits"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void FillRectangle<TSink>(in PdfIntegerRectangle rectangle, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(rectangle, limits);

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        Span<SnapCoverageRun> runs = stackalloc SnapCoverageRun[1];
        runs[0] = new SnapCoverageRun(bounds.Left, bounds.Width, isFull: true);

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            SnapCoverageRow row = new(y, bounds.Left, runs, ReadOnlySpan<float>.Empty);
            sink.AddRow(row);
        }
    }

    private static float ApplyFillRule(float winding, PdfPathFillType fillType)
    {
        float magnitude = Math.Abs(winding);

        if (fillType == PdfPathFillType.EvenOdd)
        {
            magnitude -= 2 * (float)Math.Floor(magnitude * 0.5f);

            return (magnitude > 1) ? 2 - magnitude : magnitude;
        }
        else
        {
            return Math.Min(magnitude, 1f);
        }
    }

    private static void AddSplit(in Span<float> splits, ref int splitCount, float t)
    {
        if (t > 0 && t < 1)
        {
            splits[splitCount] = t;
            splitCount++;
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

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void RasterizeArea<TSink>(PdfPathFillType fillType, in PdfIntegerRectangle bounds, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        int width = bounds.Width;
        int nextEdge = 0;
        int activeCount = 0;
        ref int rowEnds = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_rowEndsOffset, _rowEndsLength)));
        ref int activeEdges = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_activeEdgesOffset, _activeEdgesLength)));
        ref PreparedEdge preparedEdges = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PreparedEdge>(GetWorkingBytes(_edgesOffset, _edgesLength)));
        ref float accumulation = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(GetWorkingBytes(_accumulationOffset, _accumulationLength)));

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            float rowBottom = y + 1;
            int rowEnd = Unsafe.Add(ref rowEnds, y - bounds.Top);

            while (nextEdge < rowEnd)
            {
                Unsafe.Add(ref activeEdges, activeCount) = nextEdge;
                activeCount++;
                nextEdge++;
            }

            if (activeCount == 0)
            {
                continue;
            }

            _touchedLeft = int.MaxValue;
            _touchedRight = int.MinValue;
            int keptCount = 0;

            for (int activeIndex = 0; activeIndex < activeCount; activeIndex++)
            {
                int edgeIndex = Unsafe.Add(ref activeEdges, activeIndex);
                ref PreparedEdge edge = ref Unsafe.Add(ref preparedEdges, edgeIndex);

                if (edge.Bottom <= y)
                {
                    continue;
                }

                Unsafe.Add(ref activeEdges, keptCount) = edgeIndex;
                keptCount++;

                float top = Math.Max(edge.Top, y);
                float bottom = Math.Min(edge.Bottom, rowBottom);
                AccumulateClippedPiece(ref accumulation, edge.GetX(top), edge.GetX(bottom), (bottom - top) * edge.Direction, width);
            }

            activeCount = keptCount;

            if (_touchedLeft <= _touchedRight)
            {
                EmitAreaRow(y, bounds.Left, width, fillType, ref sink);
            }
        }
    }

    /// <summary>
    /// Adds a piece of an edge with its parts outside columns 0 to <paramref name="width"/> moved onto the nearest
    /// boundary, where they affect the columns inside the same way.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void AccumulateClippedPiece(ref float accumulation, float startX, float endX, float signedHeight, int width)
    {
        if (startX >= 0 && startX <= width && endX >= 0 && endX <= width)
        {
            AccumulatePiece(ref accumulation, startX, endX, signedHeight);
            return;
        }

        Span<float> splits = stackalloc float[4];
        int splitCount = 0;
        splits[splitCount] = 0;
        splitCount++;

        float deltaX = endX - startX;

        if (deltaX != 0)
        {
            AddSplit(splits, ref splitCount, (0 - startX) / deltaX);
            AddSplit(splits, ref splitCount, (width - startX) / deltaX);
        }

        splits[splitCount] = 1;
        splitCount++;

        if (splitCount == 4 && splits[1] > splits[2])
        {
            (splits[1], splits[2]) = (splits[2], splits[1]);
        }

        for (int index = 1; index < splitCount; index++)
        {
            float pieceStart = splits[index - 1];
            float pieceEnd = splits[index];
            float pieceStartX = Math.Max(0, Math.Min(width, startX + (deltaX * pieceStart)));
            float pieceEndX = Math.Max(0, Math.Min(width, startX + (deltaX * pieceEnd)));

            AccumulatePiece(ref accumulation, pieceStartX, pieceEndX, signedHeight * (pieceEnd - pieceStart));
        }
    }

    /// <summary>
    /// Adds the signed area a piece of an edge sweeps within the row to the accumulation, whose running sum along the
    /// row is the winding number integrated over each pixel.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void AccumulatePiece(ref float accumulation, float startX, float endX, float signedHeight)
    {
        float left = Math.Min(startX, endX);
        float right = Math.Max(startX, endX);
        var leftFloor = (float)Math.Floor(left);
        var leftColumn = (int)leftFloor;
        var rightCeiling = (float)Math.Ceiling(right);
        var rightColumn = (int)rightCeiling;
        ref float leftCell = ref Unsafe.Add(ref accumulation, leftColumn);

        _touchedLeft = Math.Min(_touchedLeft, leftColumn);

        if (rightColumn <= leftColumn + 1)
        {
            float middle = (0.5f * (startX + endX)) - leftFloor;
            leftCell += signedHeight - (signedHeight * middle);
            Unsafe.Add(ref leftCell, 1) += signedHeight * middle;
            _touchedRight = Math.Max(_touchedRight, leftColumn + 1);
        }
        else
        {
            float inverseWidth = 1 / (right - left);
            float leftFraction = left - leftFloor;
            float firstArea = 0.5f * inverseWidth * (1 - leftFraction) * (1 - leftFraction);
            float rightFraction = right - rightCeiling + 1;
            float lastArea = 0.5f * inverseWidth * rightFraction * rightFraction;
            int columnCount = rightColumn - leftColumn;

            leftCell += signedHeight * firstArea;

            if (columnCount == 2)
            {
                Unsafe.Add(ref leftCell, 1) += signedHeight * (1 - firstArea - lastArea);
            }
            else
            {
                float secondArea = inverseWidth * (1.5f - leftFraction);
                float middleArea = signedHeight * inverseWidth;
                Unsafe.Add(ref leftCell, 1) += signedHeight * (secondArea - firstArea);
                ref float cell = ref Unsafe.Add(ref leftCell, 2);

                for (int column = 2; column < columnCount - 1; column++)
                {
                    cell += middleArea;
                    cell = ref Unsafe.Add(ref cell, 1);
                }

                float beforeLastArea = secondArea + ((columnCount - 3) * inverseWidth);
                Unsafe.Add(ref leftCell, columnCount - 1) += signedHeight * (1 - beforeLastArea - lastArea);
            }

            Unsafe.Add(ref leftCell, columnCount) += signedHeight * lastArea;
            _touchedRight = Math.Max(_touchedRight, rightColumn);
        }
    }

    /// <summary>
    /// Turns the accumulation between the touched columns into coverage runs and clears it; outside those columns the
    /// winding of closed contours is 0.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void EmitAreaRow<TSink>(int y, int left, int width, PdfPathFillType fillType, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        Span<float> accumulationValues = MemoryMarshal.Cast<byte, float>(GetWorkingBytes(_accumulationOffset, _accumulationLength));
        Span<float> coverageValues = MemoryMarshal.Cast<byte, float>(GetWorkingBytes(_coverageOffset, _coverageLength));
        Span<SnapCoverageRun> runs = MemoryMarshal.Cast<byte, SnapCoverageRun>(GetWorkingBytes(_runsOffset, _runsLength));
        int firstColumn = _touchedLeft;
        int endColumn = Math.Min(width, _touchedRight + 1);
        int runCount = 0;
        int runStart = 0;
        var runIsFull = false;
        var inRun = false;
        float winding = 0;
        ref float accumulation = ref Unsafe.Add(ref MemoryMarshal.GetReference(accumulationValues), firstColumn);
        ref float coverageValue = ref Unsafe.Add(ref MemoryMarshal.GetReference(coverageValues), firstColumn);

        for (int column = firstColumn; column < endColumn; column++)
        {
            winding += accumulation;
            float coverage = ApplyFillRule(winding, fillType);
            coverageValue = coverage;
            accumulation = ref Unsafe.Add(ref accumulation, 1);
            coverageValue = ref Unsafe.Add(ref coverageValue, 1);

            bool isCovered = coverage > EmptyCoverage;
            bool isFull = coverage >= FullCoverage;

            if (inRun && (!isCovered || isFull != runIsFull))
            {
                runs[runCount] = new SnapCoverageRun(left + runStart, column - runStart, runIsFull);
                runCount++;
                inRun = false;
            }

            if (isCovered && !inRun)
            {
                runStart = column;
                runIsFull = isFull;
                inRun = true;
            }
        }

        if (inRun)
        {
            runs[runCount] = new SnapCoverageRun(left + runStart, endColumn - runStart, runIsFull);
            runCount++;
        }

        accumulationValues.Slice(firstColumn, _touchedRight - firstColumn + 1).Clear();

        if (runCount > 0)
        {
            SnapCoverageRow row = new(y, left, runs.Slice(0, runCount), coverageValues.Slice(0, width));
            sink.AddRow(row);
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void RasterizePoints<TSink>(PdfPathFillType fillType, in PdfIntegerRectangle bounds, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        int nextEdge = 0;
        int activeCount = 0;
        ref int rowEnds = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_rowEndsOffset, _rowEndsLength)));
        ref int activeEdges = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_activeEdgesOffset, _activeEdgesLength)));
        ref float crossingPositions = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(GetWorkingBytes(_crossingPositionsOffset, _crossingPositionsLength)));
        ref PreparedEdge preparedEdges = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PreparedEdge>(GetWorkingBytes(_edgesOffset, _edgesLength)));

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            float centerY = y + 0.5f;
            int rowEnd = Unsafe.Add(ref rowEnds, y - bounds.Top);

            // An edge holds the pixel centers in [top, bottom): a center on its lower end belongs to the edge below,
            // so a shared vertex is counted once.
            while (nextEdge < rowEnd)
            {
                Unsafe.Add(ref activeEdges, activeCount) = nextEdge;
                activeCount++;
                nextEdge++;
            }

            int keptCount = 0;

            for (int activeIndex = 0; activeIndex < activeCount; activeIndex++)
            {
                int edgeIndex = Unsafe.Add(ref activeEdges, activeIndex);
                ref PreparedEdge edge = ref Unsafe.Add(ref preparedEdges, edgeIndex);

                if (centerY >= edge.Bottom)
                {
                    continue;
                }

                InsertCrossing(ref activeEdges, ref crossingPositions, keptCount, edgeIndex, edge.GetX(centerY));
                keptCount++;
            }

            activeCount = keptCount;

            if (keptCount > 1)
            {
                EmitPointRow(
                    y,
                    bounds.Left,
                    bounds.Width,
                    MemoryMarshal.Cast<byte, PreparedEdge>(GetWorkingBytes(_edgesOffset, _edgesLength)),
                    MemoryMarshal.Cast<byte, int>(GetWorkingBytes(_activeEdgesOffset, _activeEdgesLength)),
                    MemoryMarshal.Cast<byte, float>(GetWorkingBytes(_crossingPositionsOffset, _crossingPositionsLength)),
                    keptCount,
                    fillType,
                    MemoryMarshal.Cast<byte, SnapCoverageRun>(GetWorkingBytes(_runsOffset, _runsLength)),
                    ref sink);
            }
        }
    }

    /// <summary>
    /// Writes every pixel <paramref name="triangle"/> touches, within <paramref name="limits"/>, as one full run per row
    /// (ISO 32000-2 10.7.4).
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void FillTriangle<TSink>(in SnapTriangle triangle, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        PdfIntegerRectangle? touchedPixels = triangle.TouchedPixels;

        if (touchedPixels == null)
        {
            return;
        }

        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(touchedPixels.Value, limits);
        Span<SnapCoverageRun> runs = stackalloc SnapCoverageRun[1];

        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            float minX = float.MaxValue;
            float maxX = float.MinValue;

            AddRowExtent(triangle.Point0, triangle.Point1, triangle.Slope01, y, ref minX, ref maxX);
            AddRowExtent(triangle.Point1, triangle.Point2, triangle.Slope12, y, ref minX, ref maxX);
            AddRowExtent(triangle.Point2, triangle.Point0, triangle.Slope20, y, ref minX, ref maxX);

            int firstColumn = Math.Max(bounds.Left, (int)Math.Floor(minX));
            int endColumn = Math.Min(bounds.Right, (int)Math.Floor(maxX) + 1);

            if (endColumn > firstColumn)
            {
                runs[0] = new SnapCoverageRun(firstColumn, endColumn - firstColumn, isFull: true);
                sink.AddRow(new SnapCoverageRow(y, firstColumn, runs, ReadOnlySpan<float>.Empty));
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddRowExtent(in PdfPoint start, in PdfPoint end, float slope, int y, ref float minX, ref float maxX)
    {
        float top = Math.Max(Math.Min(start.Y, end.Y), y);
        float bottom = Math.Min(Math.Max(start.Y, end.Y), y + 1);

        if (top > bottom)
        {
            // The edge does not reach the row.
        }
        else if (start.Y == end.Y)
        {
            minX = Math.Min(minX, Math.Min(start.X, end.X));
            maxX = Math.Max(maxX, Math.Max(start.X, end.X));
        }
        else
        {
            float topX = start.X + ((top - start.Y) * slope);
            float bottomX = start.X + ((bottom - start.Y) * slope);

            minX = Math.Min(minX, Math.Min(topX, bottomX));
            maxX = Math.Max(maxX, Math.Max(topX, bottomX));
        }
    }

    /// <summary>
    /// Inserts the crossing of an active edge among the <paramref name="count"/> already sorted by position, keeping the
    /// active edges in the same order.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void InsertCrossing(ref int activeEdges, ref float crossingPositions, int count, int edgeIndex, float crossing)
    {
        int position = count;

        while (position > 0 && Unsafe.Add(ref crossingPositions, position - 1) > crossing)
        {
            Unsafe.Add(ref activeEdges, position) = Unsafe.Add(ref activeEdges, position - 1);
            Unsafe.Add(ref crossingPositions, position) = Unsafe.Add(ref crossingPositions, position - 1);
            position--;
        }

        Unsafe.Add(ref activeEdges, position) = edgeIndex;
        Unsafe.Add(ref crossingPositions, position) = crossing;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void EmitPointRow<TSink>(
        int y,
        int left,
        int width,
        in ReadOnlySpan<PreparedEdge> edges,
        in ReadOnlySpan<int> activeEdgeIndices,
        in ReadOnlySpan<float> crossings,
        int crossingCount,
        PdfPathFillType fillType,
        in Span<SnapCoverageRun> runs,
        ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        int runCount = 0;
        int winding = 0;
        ref PreparedEdge preparedEdges = ref MemoryMarshal.GetReference(edges);
        ref int activeEdges = ref MemoryMarshal.GetReference(activeEdgeIndices);
        ref float crossingPositions = ref MemoryMarshal.GetReference(crossings);
        ref SnapCoverageRun firstRun = ref MemoryMarshal.GetReference(runs);
        ref SnapCoverageRun previousRun = ref firstRun;

        for (int index = 0; index < crossingCount - 1; index++)
        {
            winding += (int)Unsafe.Add(ref preparedEdges, Unsafe.Add(ref activeEdges, index)).Direction;

            bool isInside = (fillType == PdfPathFillType.EvenOdd)
                ? (winding & 1) != 0
                : winding != 0;

            if (!isInside)
            {
                continue;
            }

            // Pixel i is covered when its center i + 0.5 lies in [start, end).
            var firstColumn = (int)Math.Max(0, Math.Ceiling(Unsafe.Add(ref crossingPositions, index) - 0.5));
            var endColumn = (int)Math.Min(width, Math.Ceiling(Unsafe.Add(ref crossingPositions, index + 1) - 0.5));

            if (endColumn <= firstColumn)
            {
                continue;
            }

            if (runCount > 0 && previousRun.Left + previousRun.Count == left + firstColumn)
            {
                previousRun = new SnapCoverageRun(previousRun.Left, previousRun.Count + endColumn - firstColumn, isFull: true);
            }
            else
            {
                previousRun = ref Unsafe.Add(ref firstRun, runCount);
                previousRun = new SnapCoverageRun(left + firstColumn, endColumn - firstColumn, isFull: true);
                runCount++;
            }
        }

        if (runCount > 0)
        {
            SnapCoverageRow row = new(y, left, runs.Slice(0, runCount), ReadOnlySpan<float>.Empty);
            sink.AddRow(row);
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
