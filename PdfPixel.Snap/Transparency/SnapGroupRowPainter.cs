using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Paints a row of a closed group as an element's source, through the shape of the element's geometry.
/// </summary>
internal readonly struct SnapGroupRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapLayer _group;
    private readonly SnapColorConverter? _converter;
    private readonly SnapSpotMixer? _spotMixer;
    private readonly PdfPaint _paint;

    public SnapGroupRowPainter(PdfSnapSurface surface, SnapLayer group, PdfPaint paint)
    {
        _surface = surface;
        _group = group;
        _converter = surface.Target.GetGroupConverter(group, paint);
        _spotMixer = surface.Target.GetSpotMixer(group, paint);
        _paint = paint;
    }

    /// <inheritdoc />
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        SnapRowValues mask = _surface.GetMaskRow(y, left, count);

        _surface.Target.ComposeGroupRow(y, left, count, _group, _converter, _spotMixer, coverage, mask, _paint);
    }
}
