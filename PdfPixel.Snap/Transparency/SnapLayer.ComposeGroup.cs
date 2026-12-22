using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Transparency;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

internal sealed partial class SnapLayer
{
    /// <summary>
    /// Returns the converter for a closed <paramref name="group"/>'s colors and spot colorants into
    /// <see cref="ColorSpace"/> and this layer's spot colorants (11.7.2, 11.7.3), each layer's device colors interpreted
    /// in its own mapping, or <see langword="null"/> when both composite in the same color space with the same spot
    /// colorants.
    /// </summary>
    public SnapColorConverter? GetGroupConverter(SnapLayer group, PdfPaint paint)
    {
        SnapColorConverter? converter = null;

        if (!ReferenceEquals(group.ColorSpace, ColorSpace) || !group.SpotColorants.Equals(SpotColorants))
        {
            PdfPaint groupPaint = paint.WithColorSpace(group.ColorSpace);

            converter = GetConverter(groupPaint, group.DeviceColorMapping, group.SpotColorants, transferFunction: null);
        }

        return converter;
    }

    /// <summary>
    /// Composites a row of a closed group into this layer as one element (11.4.8) through the runs of
    /// <paramref name="coverage"/>, <paramref name="mask"/> given per pixel from its <see cref="SnapCoverageRow.Start"/>,
    /// within what the group's elements painted on the row.
    /// </summary>
    public void ComposeGroupRow(
        in SnapCoverageRow coverage,
        SnapLayer group,
        SnapColorConverter? converter,
        in SnapRowValues mask,
        PdfPaint paint)
    {
        int start = coverage.Start;

        foreach (SnapCoverageRun run in coverage.Runs)
        {
            ComposeGroupRun(coverage.Y, run.Left, run.Count, group, converter, coverage.GetCoverage(run), mask.Slice(run.Left - start, run.Count), paint);
        }
    }

    /// <summary>
    /// Composites a run of a closed group into this layer as one element (11.4.8), within what the group's elements
    /// painted on the row.
    /// </summary>
    private void ComposeGroupRun(
        int y,
        int left,
        int count,
        SnapLayer group,
        SnapColorConverter? converter,
        in SnapRowValues coverage,
        in SnapRowValues mask,
        PdfPaint paint)
    {
        PdfIntegerRectangle groupRow = group._rowSpans.GetElementRow(y);
        int start = Math.Max(left, groupRow.Left);
        int end = Math.Min(left + count, groupRow.Right);

        if (groupRow.IsEmpty || end <= start)
        {
            return;
        }

        int runCount = end - start;
        int offset = start - left;
        ReadOnlySpan<float> groupValues = group.ReadRow(y, start, runCount);
        SnapRowValues shapes = SnapRowValues.One;

        if (group.KeepsShape)
        {
            shapes = new SnapRowValues(group.ReadShapeRow(y, start, runCount), false);
        }

        SnapRowValues runCoverage = coverage.Slice(offset, runCount);
        SnapRowValues runMask = mask.Slice(offset, runCount);

        if (converter == null && !Knockout && paint.BlendMode.IsNormal())
        {
            ComposePremultipliedGroupRow(y, start, runCount, groupValues, shapes, runCoverage, runMask, paint);
        }
        else
        {
            ComposeSplitGroupRow(y, start, runCount, group, converter, groupValues, shapes, runCoverage, runMask, paint);
        }
    }

    /// <summary>
    /// Composites a run of a closed group into this layer with Normal, coverage and mask 1 over an opaque backdrop
    /// painted first, <paramref name="backdrop"/> its components in <see cref="ColorSpace"/> followed by alpha 1:
    /// P = f·Pg + (1 − f·αg)·B with f the paint's alpha, written without reading the run, its group shape and group
    /// alpha 1.
    /// </summary>
    public void ComposeGroupRowOverBackdrop(
        int y,
        int left,
        int count,
        SnapLayer group,
        SnapColorConverter? converter,
        in ReadOnlySpan<float> backdrop,
        PdfPaint paint)
    {
        int firstPixel = GetPixelIndex(left, y);
        PdfIntegerRectangle groupRow = group._rowSpans.GetElementRow(y);
        int start = Math.Max(left, groupRow.Left);
        int end = Math.Min(left + count, groupRow.Right);

        MarkPainted(y, left, count);
        GetGroupShapes(firstPixel, count).Fill(1f);
        GetGroupAlphas(firstPixel, count).Fill(1f);

        if (groupRow.IsEmpty || end <= start)
        {
            _pixels.Fill(y, left, count, backdrop);
        }
        else
        {
            int runCount = end - start;
            int right = left + count;

            if (start > left)
            {
                _pixels.Fill(y, left, start - left, backdrop);
            }

            if (right > end)
            {
                _pixels.Fill(y, end, right - end, backdrop);
            }

            using SnapLayerRun run = _pixels.Overwrite(y, start, runCount);
            Span<float> runResults = run.Values;
            ReadOnlySpan<float> groupValues = group.ReadRow(y, start, runCount);

            if (converter == null)
            {
                SnapGroupCompositing.ComposeGroupOverBackdrop(groupValues, runResults, backdrop, paint.Alpha, _componentCount);
            }
            else
            {
                Span<float> sourceColors = _scratch.GetSourceColors(runCount * _componentCount);
                Span<float> sourceAlphas = _scratch.GetSourceAlphas(runCount);

                SplitGroupRow(group, converter, groupValues, sourceColors, sourceAlphas, runCount);

                backdrop.CopyTo(runResults);
                SnapLayerPixels.Replicate(MemoryMarshal.AsBytes(runResults), _pixelStride * sizeof(float));

                SnapRowValues colors = new(sourceColors, false);
                SnapRowValues alphas = new(sourceAlphas, false);
                SnapSourceRow row = new(y, start, runCount, colors, SnapRowValues.One, SnapRowValues.One, alphas, SnapRowValues.One, paint.Alpha, paint.AlphaIsShape, keptComponents: 0);
                SnapElementCompositing.ComposeElement(row, runResults, Span<float>.Empty, _componentCount);
            }
        }
    }

    private void ComposePremultipliedGroupRow(
        int y,
        int start,
        int runCount,
        in ReadOnlySpan<float> groupValues,
        in SnapRowValues shapes,
        in SnapRowValues coverage,
        in SnapRowValues mask,
        PdfPaint paint)
    {
        int firstPixel = GetPixelIndex(start, y);
        using SnapLayerRun run = _pixels.Open(y, start, runCount);
        Span<float> results = run.Values;
        Span<float> groupShapes = GetGroupShapes(firstPixel, runCount);
        Span<float> groupAlphas = GetGroupAlphas(firstPixel, runCount);
        SnapSourceRow row = new(y, start, runCount, SnapRowValues.One, coverage, shapes, SnapRowValues.One, mask, paint.Alpha, paint.AlphaIsShape, keptComponents: 0);

        MarkPainted(y, start, runCount);
        SnapGroupCompositing.ComposeGroup(row, groupValues, results, groupShapes, groupAlphas, _componentCount);
    }

    private void ComposeSplitGroupRow(
        int y,
        int start,
        int runCount,
        SnapLayer group,
        SnapColorConverter? converter,
        in ReadOnlySpan<float> groupValues,
        in SnapRowValues shapes,
        in SnapRowValues coverage,
        in SnapRowValues mask,
        PdfPaint paint)
    {
        Span<float> sourceColors = _scratch.GetSourceColors(runCount * _componentCount);
        Span<float> sourceAlphas = _scratch.GetSourceAlphas(runCount);

        SplitGroupRow(group, converter, groupValues, sourceColors, sourceAlphas, runCount);

        SnapRowValues colors = new(sourceColors, false);
        SnapRowValues alphas = new(sourceAlphas, false);
        SnapSourceRow row = new(y, start, runCount, colors, coverage, shapes, alphas, mask, paint.Alpha, paint.AlphaIsShape, keptComponents: 0);

        Compose(row, paint.BlendMode);
    }

    /// <summary>
    /// Splits a run of a closed group's result into its colors, converted into <see cref="ColorSpace"/> by
    /// <paramref name="converter"/> when it has one, and its alphas.
    /// </summary>
    private void SplitGroupRow(
        SnapLayer group,
        SnapColorConverter? converter,
        in ReadOnlySpan<float> groupValues,
        in Span<float> sourceColors,
        in Span<float> sourceAlphas,
        int runCount)
    {
        if (converter == null)
        {
            SnapGroupCompositing.SplitGroupResult(groupValues, sourceColors, sourceAlphas, _componentCount);
        }
        else
        {
            int groupComponentCount = group._componentCount;
            Span<float> groupColors = _scratch.GetGroupColors(runCount * groupComponentCount);
            SnapGroupCompositing.SplitGroupResult(groupValues, groupColors, sourceAlphas, groupComponentCount);
            SnapGroupCompositing.ConvertGroupColors(converter, groupColors, groupComponentCount, sourceAlphas, sourceColors, _componentCount, runCount);
        }
    }
}
