using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gathers the Gouraud-interpolated colors of one mesh triangle at the centers of the pixels it touches, for them to be
/// painted once afterwards.
/// </summary>
internal readonly struct SnapMeshTriangleSink : ISnapCoverageSink
{
    private readonly SnapColorConverter _converter;
    private readonly PdfPoint _point0;
    private readonly PdfPoint _point1;
    private readonly PdfPoint _point2;
    private readonly float _inverseArea;
    private readonly float[] _vertexColors;
    private readonly int _color0Offset;
    private readonly int _color1Offset;
    private readonly int _color2Offset;
    private readonly int _vertexComponentCount;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly int _componentCount;
    private readonly PdfMemoryBlock _components;
    private readonly PdfMemoryBlock _colors;
    private readonly PdfMemoryBlock _shapes;

    /// <summary>
    /// Initializes a sink for <paramref name="triangle"/> in pixel coordinates, its vertex colors at
    /// <paramref name="color0Offset"/>, <paramref name="color1Offset"/> and <paramref name="color2Offset"/> of
    /// <paramref name="vertexColors"/>, interpolating a run into the floats of <paramref name="components"/>, gathering
    /// into the floats of <paramref name="colors"/> and setting the float shapes of <paramref name="shapes"/> to 1, one per
    /// pixel of <paramref name="meshBounds"/>.
    /// </summary>
    public SnapMeshTriangleSink(
        SnapColorConverter converter,
        in SnapTriangle triangle,
        float[] vertexColors,
        int color0Offset,
        int color1Offset,
        int color2Offset,
        int vertexComponentCount,
        in PdfIntegerRectangle meshBounds,
        int componentCount,
        in PdfMemoryBlock components,
        in PdfMemoryBlock colors,
        in PdfMemoryBlock shapes)
    {
        _converter = converter;
        _point0 = triangle.Point0;
        _point1 = triangle.Point1;
        _point2 = triangle.Point2;
        _inverseArea = triangle.InverseDoubleArea;
        _vertexColors = vertexColors;
        _color0Offset = color0Offset;
        _color1Offset = color1Offset;
        _color2Offset = color2Offset;
        _vertexComponentCount = vertexComponentCount;
        _meshBounds = meshBounds;
        _componentCount = componentCount;
        _components = components;
        _colors = colors;
        _shapes = shapes;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void AddRow(in SnapCoverageRow row)
    {
        int y = row.Y;
        ref float vertexColors = ref MemoryMarshal.GetReference(_vertexColors.AsSpan());
        ref float color0 = ref Unsafe.Add(ref vertexColors, _color0Offset);
        ref float color1 = ref Unsafe.Add(ref vertexColors, _color1Offset);
        ref float color2 = ref Unsafe.Add(ref vertexColors, _color2Offset);
        Span<float> runComponents = MemoryMarshal.Cast<byte, float>(_components.Span);
        float centerY = y + 0.5f;
        int rowStart = (y - _meshBounds.Top) * _meshBounds.Width;
        ref float rowShape = ref Unsafe.Add(ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(_shapes.Span)), rowStart);
        Span<float> rowColors = MemoryMarshal.Cast<byte, float>(_colors.Span).Slice(rowStart * _componentCount);

        foreach (SnapCoverageRun run in row.Runs)
        {
            int column = run.Left - _meshBounds.Left;
            ref float shape = ref Unsafe.Add(ref rowShape, column);
            ref float components = ref MemoryMarshal.GetReference(runComponents);

            for (int index = 0; index < run.Count; index++)
            {
                float centerX = run.Left + index + 0.5f;

                // A center outside the triangle, in a pixel it only touches, takes the color of the nearest edge.
                float weight1 = Math.Max(0, (((centerX - _point0.X) * (_point2.Y - _point0.Y)) - ((_point2.X - _point0.X) * (centerY - _point0.Y))) * _inverseArea);
                float weight2 = Math.Max(0, (((_point1.X - _point0.X) * (centerY - _point0.Y)) - ((centerX - _point0.X) * (_point1.Y - _point0.Y))) * _inverseArea);
                float weight0 = Math.Max(0, 1 - weight1 - weight2);
                float inverseWeightSum = 1 / (weight0 + weight1 + weight2);

                weight0 *= inverseWeightSum;
                weight1 *= inverseWeightSum;
                weight2 *= inverseWeightSum;

                for (int component = 0; component < _vertexComponentCount; component++)
                {
                    Unsafe.Add(ref components, component) = (weight0 * Unsafe.Add(ref color0, component))
                        + (weight1 * Unsafe.Add(ref color1, component))
                        + (weight2 * Unsafe.Add(ref color2, component));
                }

                shape = 1f;
                shape = ref Unsafe.Add(ref shape, 1);
                components = ref Unsafe.Add(ref components, _vertexComponentCount);
            }

            _converter.ConvertRow(runComponents, _vertexComponentCount, rowColors.Slice(column * _componentCount, run.Count * _componentCount), run.Count);
        }
    }
}
