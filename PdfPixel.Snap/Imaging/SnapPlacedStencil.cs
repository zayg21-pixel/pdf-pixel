using PdfPixel.Geometry;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Imaging;

/// <summary>
/// A stencil mask read through an image placement: the image footprint's pixels, each covered by the resized stencil
/// coverage the placement gives it.
/// </summary>
internal sealed class SnapPlacedStencil : SnapImageStencil
{
    private readonly SnapImagePlacement _coverage;
    private readonly SnapImageFootprint _footprint;
    private readonly SnapRasterizer _rasterizer;

    public SnapPlacedStencil(SnapImagePlacement coverage, in SnapImageFootprint footprint, SnapRasterizer rasterizer)
    {
        _coverage = coverage;
        _footprint = footprint;
        _rasterizer = rasterizer;
    }

    /// <inheritdoc />
    public override void Rasterize<TSink>(in PdfIntegerRectangle limits, ref TSink sink)
    {
        SnapStencilCoverageSink<TSink> stencilSink = new(_coverage, limits.Width, sink);

        _footprint.Rasterize(_rasterizer, limits, ref stencilSink);
    }

    /// <inheritdoc />
    public override void Dispose() => _coverage.Dispose();
}
