using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Area coverage: the signed area each edge sweeps across the row, accumulated as FreeType's smooth rasterizer does.
/// </summary>
internal sealed partial class SnapRasterizer
{
    // Coverage within half an 8-bit output level of 0 or 1 is indistinguishable from it in the output, and counts as
    // that, so that the inside of an outline is a full run despite rounding in the accumulated area.
    private const float EmptyCoverage = 0.5f / 255;
    private const float FullCoverage = 1 - (0.5f / 255);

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
}
