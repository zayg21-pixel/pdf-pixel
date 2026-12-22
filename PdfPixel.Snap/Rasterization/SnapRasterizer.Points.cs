using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Point sampling: the pixels whose centers are inside, so abutting shapes share an edge with neither gap nor overlap.
/// </summary>
internal sealed partial class SnapRasterizer
{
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
}
