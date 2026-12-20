using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gathers the Gouraud-interpolated colors of one mesh triangle at the centers of the pixels it touches, for them to be
/// painted once afterwards: its vertex colors interpolated and converted, or its vertex parameters interpolated and
/// looked up in the shading's ramp.
/// </summary>
internal readonly struct SnapMeshTriangleSink : ISnapCoverageSink
{
    private readonly SnapColorConverter _converter;
    private readonly SnapGradientRamp? _ramp;
    private readonly PdfRange _parameterRange;
    private readonly float _filterWidth;
    private readonly PdfPoint _point0;
    private readonly PdfPoint _point1;
    private readonly PdfPoint _point2;
    private readonly float _inverseArea;
    private readonly int _vertex0Offset;
    private readonly int _vertex1Offset;
    private readonly int _vertex2Offset;
    private readonly int _valueCount;
    private readonly int _boundsLeft;
    private readonly int _componentCount;
    private readonly PdfMemoryBlock _components;
    private readonly PdfMemoryBlock _colors;
    private readonly PdfMemoryBlock _shapes;
    private readonly SnapMeshVertices _vertices;

    /// <summary>
    /// Initializes a sink for triangle <paramref name="triangleIndex"/> of <paramref name="vertices"/>, prepared as
    /// <paramref name="triangle"/>, whose values go through <paramref name="ramp"/> filtered over
    /// <paramref name="filterWidth"/> of the parameter when it has one, otherwise through
    /// <paramref name="converter"/>; it interpolates a run into the floats of <paramref name="components"/> and
    /// gathers into the floats of <paramref name="colors"/> and <paramref name="shapes"/>, one per pixel of the row
    /// from column <paramref name="boundsLeft"/>.
    /// </summary>
    public SnapMeshTriangleSink(
        SnapMeshVertices vertices,
        int triangleIndex,
        in SnapTriangle triangle,
        SnapColorConverter converter,
        SnapGradientRamp? ramp,
        float filterWidth,
        int boundsLeft,
        int componentCount,
        in PdfMemoryBlock components,
        in PdfMemoryBlock colors,
        in PdfMemoryBlock shapes)
    {
        _vertices = vertices;
        _converter = converter;
        _ramp = ramp;
        _parameterRange = vertices.ParameterRange.GetValueOrDefault();
        _filterWidth = filterWidth;
        _point0 = triangle.Point0;
        _point1 = triangle.Point1;
        _point2 = triangle.Point2;
        _inverseArea = triangle.InverseDoubleArea;
        _valueCount = vertices.ValueCount;
        _vertex0Offset = vertices.GetVertex(triangleIndex, 0) * _valueCount;
        _vertex1Offset = vertices.GetVertex(triangleIndex, 1) * _valueCount;
        _vertex2Offset = vertices.GetVertex(triangleIndex, 2) * _valueCount;
        _boundsLeft = boundsLeft;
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
        ref float vertexValues = ref MemoryMarshal.GetReference(_vertices.Values);
        ref float values0 = ref Unsafe.Add(ref vertexValues, _vertex0Offset);
        ref float values1 = ref Unsafe.Add(ref vertexValues, _vertex1Offset);
        ref float values2 = ref Unsafe.Add(ref vertexValues, _vertex2Offset);
        Span<float> runComponents = MemoryMarshal.Cast<byte, float>(_components.Span);
        Span<float> rowColors = MemoryMarshal.Cast<byte, float>(_colors.Span);
        ref float rowShape = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(_shapes.Span));
        float centerY = row.Y + 0.5f;

        foreach (SnapCoverageRun run in row.Runs)
        {
            int column = run.Left - _boundsLeft;
            ref float shape = ref Unsafe.Add(ref rowShape, column);
            ref float components = ref MemoryMarshal.GetReference(runComponents);

            for (int index = 0; index < run.Count; index++)
            {
                float centerX = run.Left + index + 0.5f;

                // A center outside the triangle, in a pixel it only touches, takes the values of the nearest edge.
                float weight1 = Math.Max(0, (((centerX - _point0.X) * (_point2.Y - _point0.Y)) - ((_point2.X - _point0.X) * (centerY - _point0.Y))) * _inverseArea);
                float weight2 = Math.Max(0, (((_point1.X - _point0.X) * (centerY - _point0.Y)) - ((centerX - _point0.X) * (_point1.Y - _point0.Y))) * _inverseArea);
                float weight0 = Math.Max(0, 1 - weight1 - weight2);
                float inverseWeightSum = 1 / (weight0 + weight1 + weight2);

                weight0 *= inverseWeightSum;
                weight1 *= inverseWeightSum;
                weight2 *= inverseWeightSum;

                for (int value = 0; value < _valueCount; value++)
                {
                    Unsafe.Add(ref components, value) = (weight0 * Unsafe.Add(ref values0, value))
                        + (weight1 * Unsafe.Add(ref values1, value))
                        + (weight2 * Unsafe.Add(ref values2, value));
                }

                if (_ramp != null)
                {
                    _ramp.CopyColor(_parameterRange.Normalize(components), _filterWidth, rowColors.Slice((column + index) * _componentCount, _componentCount));
                }
                else
                {
                    components = ref Unsafe.Add(ref components, _valueCount);
                }

                shape = 1f;
                shape = ref Unsafe.Add(ref shape, 1);
            }

            if (_ramp == null)
            {
                _converter.ConvertRow(runComponents, _valueCount, rowColors.Slice(column * _componentCount, run.Count * _componentCount), run.Count);
            }
        }
    }
}
