using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Paints a row of a closed group as an element's source, through the shape of the element's geometry.
/// </summary>
internal readonly struct SnapGroupRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapLayer _group;
    private readonly SnapColorConverter? _converter;
    private readonly PdfPaint _paint;

    public SnapGroupRowPainter(PdfSnapSurface surface, SnapLayer group, PdfPaint paint)
    {
        _surface = surface;
        _group = group;
        _converter = surface.Target.GetGroupConverter(group, paint, surface.VisibleColorants);
        _paint = paint;
    }

    /// <inheritdoc />
    public void PaintRow(in SnapCoverageRow row)
        => _surface.Target.ComposeGroupRow(row, _group, _converter, _surface.GetMaskRow(row), _paint);
}
