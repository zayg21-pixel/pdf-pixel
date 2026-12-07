using PdfPixel.Geometry;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// The coverage of the area an outline fills, within limits.
/// </summary>
internal readonly struct SnapOutlineSource : ISnapCoverageSource
{
    private readonly SnapRasterizer _rasterizer;
    private readonly SnapEdgeList _edges;
    private readonly PdfPathFillType _fillType;
    private readonly bool _areaCoverage;
    private readonly PdfIntegerRectangle _limits;

    /// <summary>
    /// Initializes the coverage of the outline of <paramref name="edges"/> under <paramref name="fillType"/> within
    /// <paramref name="limits"/>, produced by <paramref name="rasterizer"/>, by area when <paramref name="areaCoverage"/>
    /// is set.
    /// </summary>
    public SnapOutlineSource(SnapRasterizer rasterizer, SnapEdgeList edges, PdfPathFillType fillType, bool areaCoverage, in PdfIntegerRectangle limits)
    {
        _rasterizer = rasterizer;
        _edges = edges;
        _fillType = fillType;
        _areaCoverage = areaCoverage;
        _limits = limits;
    }

    /// <inheritdoc />
    public void Rasterize<TSink>(ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        _rasterizer.Rasterize(_edges, _fillType, _areaCoverage, _limits, ref sink);
    }
}
