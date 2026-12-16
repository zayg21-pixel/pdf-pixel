using PdfPixel.Color.Paint;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints the colors a mesh's triangles give each pixel, with shape and alpha 0 where no triangle claims the pixel.
/// </summary>
internal readonly struct SnapMeshPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapMeshRows _rows;
    private readonly SnapElement _element;

    /// <summary>
    /// Initializes a painter of the rows of <paramref name="rows"/>.
    /// </summary>
    public SnapMeshPainter(PdfSnapSurface surface, SnapMeshRows rows, PdfPaint paint, ulong keptComponents)
    {
        _surface = surface;
        _rows = rows;
        _element = new SnapElement(paint, paint.Alpha, keptComponents);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(in SnapCoverageRow row)
    {
        int start = row.Start;
        int count = row.End - start;

        _rows.MoveToRow(row.Y);

        SnapRowValues colors = new(_rows.GetColors(start, count), false);
        SnapRowValues shapes = new(_rows.GetShapes(start, count), false);

        _surface.PaintRow(row, colors, shapes, shapes, _element);
    }
}
