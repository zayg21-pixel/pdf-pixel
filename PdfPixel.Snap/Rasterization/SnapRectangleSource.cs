using PdfPixel.Geometry;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// The coverage of whole pixels, fully covered, within limits.
/// </summary>
internal readonly struct SnapRectangleSource : ISnapCoverageSource
{
    private readonly PdfIntegerRectangle _pixels;
    private readonly PdfIntegerRectangle _limits;

    /// <summary>
    /// Initializes the coverage of <paramref name="pixels"/> within <paramref name="limits"/>.
    /// </summary>
    public SnapRectangleSource(in PdfIntegerRectangle pixels, in PdfIntegerRectangle limits)
    {
        _pixels = pixels;
        _limits = limits;
    }

    /// <inheritdoc />
    public void Rasterize<TSink>(ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        SnapFullCoverage.FillRectangle(_pixels, _limits, ref sink);
    }
}
