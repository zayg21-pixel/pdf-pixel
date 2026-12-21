using PdfPixel.Color.Paint;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Paints every pixel of a row in one color and alpha.
/// </summary>
internal readonly struct SnapSolidRowPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly float[] _color;
    private readonly SnapElement _element;

    public SnapSolidRowPainter(PdfSnapSurface surface, float[] color, float alpha, PdfPaint paint, ulong keptComponents)
    {
        _surface = surface;
        _color = color;
        _element = new SnapElement(paint, alpha, keptComponents);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PaintRow(in SnapCoverageRow row)
        => _surface.PaintRow(row, new SnapRowValues(_color, true), SnapRowValues.One, SnapRowValues.One, _element);
}
