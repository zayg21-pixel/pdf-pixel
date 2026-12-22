using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// Coverage of shapes whose pixels are either fully covered or not at all, one full run per row.
/// </summary>
internal static class SnapFullCoverage
{
    /// <summary>
    /// Writes one full run per row of the whole-pixel <paramref name="rectangle"/> within <paramref name="limits"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void FillRectangle<TSink>(in PdfIntegerRectangle rectangle, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(rectangle, limits);

        if (!bounds.HasArea)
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
}
