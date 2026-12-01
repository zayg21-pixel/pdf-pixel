using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints the colors gathered from a mesh's triangles once per pixel, skipping pixels no triangle claimed.
/// </summary>
internal readonly struct SnapMeshPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly Memory<byte> _colors;
    private readonly Memory<byte> _hasColor;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly PdfPaint _paint;

    /// <summary>
    /// Initializes a painter of the floats of <paramref name="colors"/> where the booleans of
    /// <paramref name="hasColor"/> are set, one per pixel of <paramref name="meshBounds"/>.
    /// </summary>
    public SnapMeshPainter(PdfSnapSurface surface, in Memory<byte> colors, in Memory<byte> hasColor, in PdfIntegerRectangle meshBounds, PdfPaint paint)
    {
        _surface = surface;
        _colors = colors;
        _hasColor = hasColor;
        _meshBounds = meshBounds;
        _paint = paint;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, Span<float> shapes)
    {
        int count = shapes.Length;
        int componentCount = _surface.ComponentCount;
        int rowStart = ((y - _meshBounds.Top) * _meshBounds.Width) + (left - _meshBounds.Left);
        ref bool hasColor = ref Unsafe.Add(ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, bool>(_hasColor.Span)), rowStart);
        ref float shape = ref MemoryMarshal.GetReference(shapes);

        for (int index = 0; index < count; index++)
        {
            if (!hasColor)
            {
                shape = 0;
            }

            hasColor = ref Unsafe.Add(ref hasColor, 1);
            shape = ref Unsafe.Add(ref shape, 1);
        }

        SnapRowValues colors = new(MemoryMarshal.Cast<byte, float>(_colors.Span).Slice(rowStart * componentCount, count * componentCount), false);

        _surface.PaintRow(y, left, shapes, colors, SnapRowValues.One, _paint.Alpha, _paint);
    }
}
