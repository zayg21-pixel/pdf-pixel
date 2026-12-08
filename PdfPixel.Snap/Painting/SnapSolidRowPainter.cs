using PdfPixel.Color.Paint;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Paints every pixel of a row in one color and alpha.
/// </summary>
internal readonly struct SnapSolidRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly float[] _color;
    private readonly float _alpha;
    private readonly PdfPaint _paint;
    private readonly ulong _keptComponents;

    public SnapSolidRowPainter(PdfSnapSurface surface, float[] color, float alpha, PdfPaint paint, ulong keptComponents)
    {
        _surface = surface;
        _color = color;
        _alpha = alpha;
        _paint = paint;
        _keptComponents = keptComponents;
    }

    /// <inheritdoc />
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
        => _surface.PaintRow(y, left, count, coverage, new SnapRowValues(_color, true), SnapRowValues.One, SnapRowValues.One, _alpha, _paint, _keptComponents);
}
