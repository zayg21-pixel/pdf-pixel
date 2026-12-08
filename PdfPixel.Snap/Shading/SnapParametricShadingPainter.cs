using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints a row of an axial or radial shading from the ramp color at each pixel center's parameter.
/// </summary>
internal readonly struct SnapParametricShadingPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapGradientRamp _ramp;
    private readonly SnapShadingParameter _getParameter;
    private readonly PdfMatrix _deviceToShading;
    private readonly PdfPaint _paint;
    private readonly ulong _keptComponents;

    public SnapParametricShadingPainter(
        PdfSnapSurface surface,
        SnapGradientRamp ramp,
        SnapShadingParameter getParameter,
        in PdfMatrix deviceToShading,
        PdfPaint paint,
        ulong keptComponents)
    {
        _surface = surface;
        _ramp = ramp;
        _getParameter = getParameter;
        _deviceToShading = deviceToShading;
        _paint = paint;
        _keptComponents = keptComponents;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(int y, int left, int count, in SnapRowValues coverage)
    {
        int componentCount = _surface.ComponentCount;
        Span<float> colors = _surface.GetRowColors(count);
        PdfPoint rowStart = _deviceToShading.MapPoint(new PdfPoint(left + 0.5f, y + 0.5f));
        ReadOnlySpan<float> rampColors = _ramp.Colors;
        ref float pixelCoverage = ref MemoryMarshal.GetReference(coverage.Values);
        int coverageStep = coverage.Step;
        Span<float> shapes = _surface.GetRowObjectShapes(count);
        ref float shape = ref MemoryMarshal.GetReference(shapes);
        int colorOffset = 0;

        for (int index = 0; index < count; index++)
        {
            float? parameter = null;

            if (pixelCoverage > 0)
            {
                parameter = _getParameter(new PdfPoint(rowStart.X + (index * _deviceToShading.ScaleX), rowStart.Y + (index * _deviceToShading.SkewY)));
            }

            if (parameter == null)
            {
                shape = 0;
            }
            else
            {
                shape = 1;
                rampColors.Slice(_ramp.GetColorOffset(parameter.Value), componentCount).CopyTo(colors.Slice(colorOffset, componentCount));
            }

            pixelCoverage = ref Unsafe.Add(ref pixelCoverage, coverageStep);
            shape = ref Unsafe.Add(ref shape, 1);
            colorOffset += componentCount;
        }

        SnapRowValues shapeValues = new(shapes, false);

        _surface.PaintRow(y, left, count, coverage, new SnapRowValues(colors, false), shapeValues, shapeValues, _paint.Alpha, _paint, _keptComponents);
    }
}
