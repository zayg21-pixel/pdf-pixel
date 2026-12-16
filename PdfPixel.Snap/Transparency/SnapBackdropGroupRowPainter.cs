using PdfPixel.Color.Paint;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Paints a row of a closed group as an element's source over its backdrop, painted first through the same shape;
/// where both replace the target's pixels, they are written at once without reading them.
/// </summary>
internal readonly struct SnapBackdropGroupRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapLayer _group;
    private readonly SnapColorConverter? _converter;
    private readonly PdfPaint _paint;
    private readonly float[] _backdropColor;
    private readonly float _backdropAlpha;
    private readonly PdfPaint _backdropPaint;
    private readonly float[] _backdropPixel;
    private readonly bool _writesOverBackdrop;

    /// <summary>
    /// Initializes a painter compositing <paramref name="group"/> with <paramref name="paint"/> over the backdrop of
    /// <paramref name="backdropColor"/>, in the target's color space, and <paramref name="backdropAlpha"/>, painted
    /// with <paramref name="backdropPaint"/>.
    /// </summary>
    public SnapBackdropGroupRowPainter(PdfSnapSurface surface, SnapLayer group, PdfPaint paint, float[] backdropColor, float backdropAlpha, PdfPaint backdropPaint)
    {
        SnapLayer target = surface.Target;
        int componentCount = target.ComponentCount;

        _surface = surface;
        _group = group;
        _converter = target.GetGroupConverter(group, paint);
        _paint = paint;
        _backdropColor = backdropColor;
        _backdropAlpha = backdropAlpha;
        _backdropPaint = backdropPaint;
        _backdropPixel = new float[componentCount + 1];
        _writesOverBackdrop = backdropAlpha == 1
            && SnapBlendFunctions.IsNormal(backdropPaint.BlendMode)
            && SnapBlendFunctions.IsNormal(paint.BlendMode)
            && !target.Knockout;

        for (int component = 0; component < componentCount; component++)
        {
            _backdropPixel[component] = backdropColor[component];
        }

        _backdropPixel[componentCount] = 1f;
    }

    /// <inheritdoc />
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        SnapRowValues mask = _surface.GetMaskRow(y, left, count);

        if (_writesOverBackdrop && coverage.IsOne && mask.IsOne)
        {
            _surface.Target.ComposeGroupRowOverBackdrop(y, left, count, _group, _converter, _backdropPixel, _paint);
        }
        else
        {
            _surface.PaintRow(y, left, count, coverage, new SnapRowValues(_backdropColor, true), SnapRowValues.One, SnapRowValues.One, _backdropAlpha, _backdropPaint, keptComponents: 0, mask);
            _surface.Target.ComposeGroupRow(y, left, count, _group, _converter, coverage, mask, _paint);
        }
    }
}
