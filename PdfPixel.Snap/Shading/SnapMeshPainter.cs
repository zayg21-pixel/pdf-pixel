using PdfPixel.Color.Paint;
using PdfPixel.Snap.Painting;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints the colors a mesh's triangles give each pixel, with shape and alpha 0 where no triangle claims the pixel.
/// </summary>
internal readonly struct SnapMeshPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapMeshRows _rows;
    private readonly PdfPaint _paint;
    private readonly ulong _keptComponents;

    /// <summary>
    /// Initializes a painter of the rows of <paramref name="rows"/>.
    /// </summary>
    public SnapMeshPainter(PdfSnapSurface surface, SnapMeshRows rows, PdfPaint paint, ulong keptComponents)
    {
        _surface = surface;
        _rows = rows;
        _paint = paint;
        _keptComponents = keptComponents;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        _rows.MoveToRow(y);

        SnapRowValues colors = new(_rows.GetColors(left, count), false);
        SnapRowValues shapes = new(_rows.GetShapes(left, count), false);

        _surface.PaintRow(y, left, count, coverage, colors, shapes, shapes, _paint.Alpha, _paint, _keptComponents);
    }
}
