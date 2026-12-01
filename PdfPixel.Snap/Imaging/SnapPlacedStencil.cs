using PdfPixel.Geometry;
using PdfPixel.Memory;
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
    private readonly PdfIntegerRectangle _limits;
    private readonly SnapRasterizer _rasterizer;
    private readonly PdfMemoryPool _memoryPool;

    public SnapPlacedStencil(SnapImagePlacement coverage, in SnapImageFootprint footprint, in PdfIntegerRectangle limits, SnapRasterizer rasterizer, PdfMemoryPool memoryPool)
    {
        _coverage = coverage;
        _footprint = footprint;
        _limits = limits;
        _rasterizer = rasterizer;
        _memoryPool = memoryPool;
    }

    /// <inheritdoc />
    public override void Rasterize<TSink>(ref TSink sink)
    {
        SnapStencilCoverageSink<TSink> stencilSink = new(_coverage, _limits.Width, sink);

        _footprint.Rasterize(_rasterizer, _memoryPool, _limits, ref stencilSink);
    }

    /// <inheritdoc />
    public override void Dispose() => _coverage.Dispose();
}
