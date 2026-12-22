using PdfPixel.Geometry;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Imaging;

/// <summary>
/// The device pixels an image covers. By the image rule, the same for color images and stencil masks: whole pixels
/// when the image lies along the device axes, otherwise its outline by pixel centers, at least one pixel across. By the
/// glyph rule of a Type 3 glyph's stencil mask: its exact outline, antialiased or by pixel centers.
/// </summary>
internal readonly struct SnapImageFootprint
{
    private readonly PdfRectangle _footprint;
    private readonly PdfMatrix _unitToDevice;
    private readonly bool _isGlyphOutline;

    /// <summary>
    /// Initializes the footprint of an image by the image rule.
    /// </summary>
    public SnapImageFootprint(PdfIntegerRectangle? pixels, in PdfRectangle footprint, in PdfMatrix unitToDevice)
    {
        Pixels = pixels;
        _footprint = footprint;
        _unitToDevice = unitToDevice;
        _isGlyphOutline = false;
        AreaCoverage = false;
    }

    private SnapImageFootprint(in PdfRectangle footprint, in PdfMatrix unitToDevice, bool areaCoverage)
    {
        Pixels = null;
        _footprint = footprint;
        _unitToDevice = unitToDevice;
        _isGlyphOutline = true;
        AreaCoverage = areaCoverage;
    }

    /// <summary>
    /// Gets the whole pixels the image covers, or <see langword="null"/> when its outline is rasterized instead.
    /// </summary>
    public PdfIntegerRectangle? Pixels { get; }

    /// <summary>
    /// Gets whether the outline is rasterized by area rather than by pixel centers.
    /// </summary>
    public bool AreaCoverage { get; }

    /// <summary>
    /// Returns the footprint of a Type 3 glyph's stencil mask by the glyph rule: its exact outline, by area when
    /// <paramref name="areaCoverage"/> is set.
    /// </summary>
    public static SnapImageFootprint CreateGlyphFootprint(in PdfRectangle footprint, in PdfMatrix unitToDevice, bool areaCoverage)
        => new(footprint, unitToDevice, areaCoverage);

    /// <summary>
    /// Replaces the content of <paramref name="edges"/> with the image's device outline.
    /// </summary>
    public void AddOutline(SnapEdgeList edges)
    {
        if (_isGlyphOutline)
        {
            PdfSnapGrid.AddImageOutline(edges, _footprint, _unitToDevice);
        }
        else
        {
            PdfSnapGrid.AddImageFootprint(edges, _footprint, _unitToDevice);
        }
    }

    /// <summary>
    /// Passes the footprint's coverage rows within <paramref name="limits"/> to <paramref name="sink"/>.
    /// </summary>
    public void Rasterize<TSink>(SnapRasterizer rasterizer, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        if (Pixels != null)
        {
            SnapFullCoverage.FillRectangle(Pixels.Value, limits, ref sink);
        }
        else
        {
            SnapEdgeList edges = rasterizer.StartOutline();
            AddOutline(edges);
            rasterizer.Rasterize(edges, PdfPathFillType.Winding, AreaCoverage, limits, ref sink);
        }
    }
}
