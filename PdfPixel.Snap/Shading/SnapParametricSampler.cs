using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gives an axial or radial shading's color at each pixel center from its ramp, filtered over the parameter range the
/// pixel spans when it filters per pixel (a ramp filtered once for the whole shading needs none).
/// </summary>
internal readonly struct SnapParametricSampler<TParameter> : ISnapShadingSampler
    where TParameter : ISnapShadingParameter
{
    private readonly TParameter _parameter;
    private readonly SnapGradientRamp _ramp;
    private readonly PdfMatrix _deviceToShading;
    private readonly bool _filtersPerPixel;
    private readonly int _componentCount;

    public SnapParametricSampler(TParameter parameter, SnapGradientRamp ramp, in PdfMatrix deviceToShading, bool filtersPerPixel, int componentCount)
    {
        _parameter = parameter;
        _ramp = ramp;
        _deviceToShading = deviceToShading;
        _filtersPerPixel = filtersPerPixel;
        _componentCount = componentCount;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void SampleRow(in SnapCoverageRow row, in SnapColumnSpan columns, in Span<float> colors, in Span<float> shapes)
    {
        int start = row.Start;
        PdfPoint rowStart = _deviceToShading.MapPoint(new PdfPoint(start + 0.5f, row.Y + 0.5f));
        PdfPoint columnStep = new(_deviceToShading.ScaleX, _deviceToShading.SkewY);
        PdfPoint rowStep = new(_deviceToShading.SkewX, _deviceToShading.ScaleY);

        foreach (SnapCoverageRun run in row.Runs)
        {
            int first = Math.Max(run.Left, columns.Left);
            int last = Math.Min(run.Left + run.Count, columns.Right);

            if (first < last)
            {
                SnapRowValues coverage = row.GetCoverage(run);
                ref float pixelCoverage = ref Unsafe.Add(ref MemoryMarshal.GetReference(coverage.Values), (first - run.Left) * coverage.Step);

                for (int index = first - start; index < last - start; index++)
                {
                    float? parameter = null;
                    PdfPoint point = new(rowStart.X + (index * columnStep.X), rowStart.Y + (index * columnStep.Y));

                    if (pixelCoverage > 0)
                    {
                        parameter = _parameter.GetParameter(point);
                    }

                    if (parameter != null)
                    {
                        shapes[index] = 1;
                        _ramp.CopyColor(parameter.Value, GetFilterWidth(point, parameter.Value, columnStep, rowStep), colors.Slice(index * _componentCount, _componentCount));
                    }

                    pixelCoverage = ref Unsafe.Add(ref pixelCoverage, coverage.Step);
                }
            }
        }
    }

    /// <summary>
    /// Returns the range of t the pixel centered on <paramref name="point"/> spans when the sampler filters per pixel:
    /// the change of t across one pixel along each device axis; 0 otherwise.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float GetFilterWidth(in PdfPoint point, float parameter, in PdfPoint columnStep, in PdfPoint rowStep)
    {
        float width = 0;

        if (_filtersPerPixel)
        {
            float? columnParameter = _parameter.GetParameter(new PdfPoint(point.X + columnStep.X, point.Y + columnStep.Y));
            float? rowParameter = _parameter.GetParameter(new PdfPoint(point.X + rowStep.X, point.Y + rowStep.Y));

            if (columnParameter != null)
            {
                width += Math.Abs(columnParameter.Value - parameter);
            }

            if (rowParameter != null)
            {
                width += Math.Abs(rowParameter.Value - parameter);
            }
        }

        return width;
    }
}
