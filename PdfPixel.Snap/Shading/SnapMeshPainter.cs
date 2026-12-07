using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints the colors gathered from a mesh's triangles once per pixel, with shape and alpha 0 where no triangle claimed
/// the pixel.
/// </summary>
internal readonly struct SnapMeshPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly Memory<byte> _colors;
    private readonly Memory<byte> _shapes;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly PdfPaint _paint;

    /// <summary>
    /// Initializes a painter of the floats of <paramref name="colors"/> with the float shapes of
    /// <paramref name="shapes"/>, one per pixel of <paramref name="meshBounds"/>.
    /// </summary>
    public SnapMeshPainter(PdfSnapSurface surface, in Memory<byte> colors, in Memory<byte> shapes, in PdfIntegerRectangle meshBounds, PdfPaint paint)
    {
        _surface = surface;
        _colors = colors;
        _shapes = shapes;
        _meshBounds = meshBounds;
        _paint = paint;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        int componentCount = _surface.ComponentCount;
        int rowStart = ((y - _meshBounds.Top) * _meshBounds.Width) + (left - _meshBounds.Left);
        SnapRowValues colors = new(MemoryMarshal.Cast<byte, float>(_colors.Span).Slice(rowStart * componentCount, count * componentCount), false);
        SnapRowValues shapes = new(MemoryMarshal.Cast<byte, float>(_shapes.Span).Slice(rowStart, count), false);

        _surface.PaintRow(y, left, count, coverage, colors, shapes, shapes, _paint.Alpha, _paint);
    }
}
