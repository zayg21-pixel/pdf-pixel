using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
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
    private readonly SnapElement _element;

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
        _element = new SnapElement(paint, paint.Alpha, keptComponents);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(in SnapCoverageRow row)
    {
        int componentCount = _surface.ComponentCount;
        int start = row.Start;
        int count = row.End - start;
        Span<float> colors = _surface.GetRowColors(count);
        Span<float> shapes = _surface.GetRowObjectShapes(count);
        PdfPoint rowStart = _deviceToShading.MapPoint(new PdfPoint(start + 0.5f, row.Y + 0.5f));
        ReadOnlySpan<float> rampColors = _ramp.Colors;

        foreach (SnapCoverageRun run in row.Runs)
        {
            SnapRowValues coverage = row.GetCoverage(run);
            ref float pixelCoverage = ref MemoryMarshal.GetReference(coverage.Values);
            int coverageStep = coverage.Step;
            int firstIndex = run.Left - start;
            ref float shape = ref Unsafe.Add(ref MemoryMarshal.GetReference(shapes), firstIndex);

            for (int index = firstIndex; index < firstIndex + run.Count; index++)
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
                    rampColors.Slice(_ramp.GetColorOffset(parameter.Value), componentCount).CopyTo(colors.Slice(index * componentCount, componentCount));
                }

                pixelCoverage = ref Unsafe.Add(ref pixelCoverage, coverageStep);
                shape = ref Unsafe.Add(ref shape, 1);
            }
        }

        SnapRowValues shapeValues = new(shapes, false);

        _surface.PaintRow(row, new SnapRowValues(colors, false), shapeValues, shapeValues, _element);
    }
}
