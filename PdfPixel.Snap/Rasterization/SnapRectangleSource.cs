using PdfPixel.Geometry;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// The coverage of whole pixels, fully covered, within limits.
/// </summary>
internal readonly struct SnapRectangleSource : ISnapCoverageSource
{
    private readonly SnapRasterizer _rasterizer;
    private readonly PdfIntegerRectangle _pixels;
    private readonly PdfIntegerRectangle _limits;

    /// <summary>
    /// Initializes the coverage of <paramref name="pixels"/> within <paramref name="limits"/>, produced by
    /// <paramref name="rasterizer"/>.
    /// </summary>
    public SnapRectangleSource(SnapRasterizer rasterizer, in PdfIntegerRectangle pixels, in PdfIntegerRectangle limits)
    {
        _rasterizer = rasterizer;
        _pixels = pixels;
        _limits = limits;
    }

    /// <inheritdoc />
    public void Rasterize<TSink>(ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        _rasterizer.FillRectangle(_pixels, _limits, ref sink);
    }
}
