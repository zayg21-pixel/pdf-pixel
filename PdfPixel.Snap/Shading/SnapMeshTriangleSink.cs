using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gathers the Gouraud-interpolated colors of one mesh triangle at the pixel centers it contains, for the whole mesh to
/// be painted once afterwards.
/// </summary>
internal readonly struct SnapMeshTriangleSink : ISnapCoverageSink
{
    private readonly SnapColorConverter _converter;
    private readonly PdfPoint _point0;
    private readonly PdfPoint _point1;
    private readonly PdfPoint _point2;
    private readonly float[] _vertexColors;
    private readonly int _color0Offset;
    private readonly int _color1Offset;
    private readonly int _color2Offset;
    private readonly int _vertexComponentCount;
    private readonly float _inverseArea;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly int _componentCount;
    private readonly Memory<byte> _colors;
    private readonly Memory<byte> _hasColor;

    /// <summary>
    /// Initializes a sink for a triangle in pixel coordinates whose doubled signed area is
    /// <paramref name="doubleArea"/>, its vertex colors at <paramref name="color0Offset"/>,
    /// <paramref name="color1Offset"/> and <paramref name="color2Offset"/> of <paramref name="vertexColors"/>, gathering
    /// into the floats of <paramref name="colors"/> and the booleans of <paramref name="hasColor"/>, one per pixel of
    /// <paramref name="meshBounds"/>.
    /// </summary>
    public SnapMeshTriangleSink(
        SnapColorConverter converter,
        in PdfPoint point0,
        in PdfPoint point1,
        in PdfPoint point2,
        float[] vertexColors,
        int color0Offset,
        int color1Offset,
        int color2Offset,
        int vertexComponentCount,
        float doubleArea,
        in PdfIntegerRectangle meshBounds,
        int componentCount,
        in Memory<byte> colors,
        in Memory<byte> hasColor)
    {
        _converter = converter;
        _point0 = point0;
        _point1 = point1;
        _point2 = point2;
        _vertexColors = vertexColors;
        _color0Offset = color0Offset;
        _color1Offset = color1Offset;
        _color2Offset = color2Offset;
        _vertexComponentCount = vertexComponentCount;
        _inverseArea = 1 / doubleArea;
        _meshBounds = meshBounds;
        _componentCount = componentCount;
        _colors = colors;
        _hasColor = hasColor;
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
        Span<float> componentValues = stackalloc float[_vertexComponentCount];
        ref float components = ref MemoryMarshal.GetReference(componentValues);
        float centerY = y + 0.5f;
        int rowStart = (y - _meshBounds.Top) * _meshBounds.Width;
        ref bool rowHasColor = ref Unsafe.Add(ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, bool>(_hasColor.Span)), rowStart);
        ref float rowColor = ref Unsafe.Add(ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(_colors.Span)), rowStart * _componentCount);

        foreach (SnapCoverageRun run in row.Runs)
        {
            int column = run.Left - _meshBounds.Left;
            ref bool hasColor = ref Unsafe.Add(ref rowHasColor, column);
            ref float color = ref Unsafe.Add(ref rowColor, column * _componentCount);

            for (int index = 0; index < run.Count; index++)
            {
                float centerX = run.Left + index + 0.5f;

                // The center is inside; clamping only absorbs rounding right on an edge.
                float weight1 = Math.Max(0, (((centerX - _point0.X) * (_point2.Y - _point0.Y)) - ((_point2.X - _point0.X) * (centerY - _point0.Y))) * _inverseArea);
                float weight2 = Math.Max(0, (((_point1.X - _point0.X) * (centerY - _point0.Y)) - ((centerX - _point0.X) * (_point1.Y - _point0.Y))) * _inverseArea);
                float weight0 = Math.Max(0, 1 - weight1 - weight2);
                float weightSum = weight0 + weight1 + weight2;

                for (int component = 0; component < _vertexComponentCount; component++)
                {
                    float weighted = (weight0 * Unsafe.Add(ref color0, component))
                        + (weight1 * Unsafe.Add(ref color1, component))
                        + (weight2 * Unsafe.Add(ref color2, component));
                    Unsafe.Add(ref components, component) = weighted / weightSum;
                }

                _converter.Convert(ref components, ref color);
                hasColor = true;
                hasColor = ref Unsafe.Add(ref hasColor, 1);
                color = ref Unsafe.Add(ref color, _componentCount);
            }
        }
    }
}
