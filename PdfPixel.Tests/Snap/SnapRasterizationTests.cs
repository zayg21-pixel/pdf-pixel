using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using Xunit;

namespace PdfPixel.Tests.Snap;

/// <summary>
/// Tests for the Snap rasterizer: coverage, the fill rules and how abutting shapes share their pixels.
/// </summary>
public class SnapRasterizationTests
{
    private const float Tolerance = 1e-4f;
    private const int LimitSize = 64;
    private static readonly PdfIntegerRectangle Limits = new(0, 0, LimitSize, LimitSize);

    [Fact]
    public void AreaCoverage_HalfCoveredPixels_AreHalf()
    {
        float[,] coverage = Rasterize(Rectangle(2.5f, 2f, 6.5f, 4f), PdfPathFillType.Winding, areaCoverage: true);

        Assert.Equal(0.5f, coverage[2, 2], Tolerance);
        Assert.Equal(1f, coverage[3, 2], Tolerance);
        Assert.Equal(0.5f, coverage[6, 3], Tolerance);
    }

    [Fact]
    public void AreaCoverage_EvenOddRule_LeavesInnerSquareEmpty()
    {
        PdfPathBuilder builder = new();
        builder.AddRect(new PdfRectangle(0, 0, 10, 10));
        builder.AddRect(new PdfRectangle(3, 3, 7, 7));

        float[,] evenOdd = Rasterize(builder.ToPath(PdfPathFillType.EvenOdd), PdfPathFillType.EvenOdd, areaCoverage: true);
        float[,] winding = Rasterize(builder.ToPath(PdfPathFillType.Winding), PdfPathFillType.Winding, areaCoverage: true);

        Assert.Equal(0f, evenOdd[5, 5], Tolerance);
        Assert.Equal(1f, evenOdd[1, 1], Tolerance);
        Assert.Equal(1f, winding[5, 5], Tolerance);
    }

    [Fact]
    public void PointSampling_TrianglesSharingADiagonal_SplitEveryPixelExactlyOnce()
    {
        PdfPathBuilder lower = new();
        lower.MoveTo(0, 0);
        lower.LineTo(17.3f, 0);
        lower.LineTo(17.3f, 13.7f);
        lower.Close();

        PdfPathBuilder upper = new();
        upper.MoveTo(0, 0);
        upper.LineTo(17.3f, 13.7f);
        upper.LineTo(0, 13.7f);
        upper.Close();

        float[,] lowerCoverage = Rasterize(lower.ToPath(), PdfPathFillType.Winding, areaCoverage: false);
        float[,] upperCoverage = Rasterize(upper.ToPath(), PdfPathFillType.Winding, areaCoverage: false);

        for (int y = 0; y < 13; y++)
        {
            for (int x = 0; x < 17; x++)
            {
                Assert.Equal(1f, lowerCoverage[x, y] + upperCoverage[x, y]);
            }
        }
    }

    [Fact]
    public void AreaCoverage_TrianglesSharingADiagonal_SumToFullCoverage()
    {
        PdfPathBuilder lower = new();
        lower.MoveTo(0, 0);
        lower.LineTo(16, 0);
        lower.LineTo(16, 12);
        lower.Close();

        PdfPathBuilder upper = new();
        upper.MoveTo(0, 0);
        upper.LineTo(16, 12);
        upper.LineTo(0, 12);
        upper.Close();

        float[,] lowerCoverage = Rasterize(lower.ToPath(), PdfPathFillType.Winding, areaCoverage: true);
        float[,] upperCoverage = Rasterize(upper.ToPath(), PdfPathFillType.Winding, areaCoverage: true);

        for (int y = 0; y < 12; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                Assert.Equal(1f, lowerCoverage[x, y] + upperCoverage[x, y], Tolerance);
            }
        }
    }

    private static PdfPath Rectangle(float left, float top, float right, float bottom)
    {
        PdfPathBuilder builder = new();
        builder.AddRect(new PdfRectangle(left, top, right, bottom));

        return builder.ToPath();
    }

    private static float[,] Rasterize(PdfPath path, PdfPathFillType fillType, bool areaCoverage)
    {
        using PdfMemoryPool memoryPool = new();
        using SnapEdgeList edges = new(memoryPool);
        edges.AddPath(path, PdfMatrix.Identity);

        using SnapRasterizer rasterizer = new(memoryPool);
        CoverageSink sink = new(new float[LimitSize, LimitSize]);
        rasterizer.Rasterize(edges, fillType, areaCoverage, Limits, ref sink);

        return sink.Coverage;
    }

    /// <summary>
    /// Copies the coverage of every row into a grid indexed [x, y].
    /// </summary>
    private readonly struct CoverageSink : ISnapCoverageSink
    {
        public CoverageSink(float[,] coverage) => Coverage = coverage;

        public float[,] Coverage { get; }

        /// <inheritdoc />
        public void AddRow(in SnapCoverageRow row)
        {
            foreach (SnapCoverageRun run in row.Runs)
            {
                SnapRowValues values = row.GetCoverage(run);

                for (int index = 0; index < run.Count; index++)
                {
                    Coverage[run.Left + index, row.Y] = values.Values[index * values.Step];
                }
            }
        }
    }
}
