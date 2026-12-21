using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

internal sealed partial class SnapLayer
{
    /// <summary>
    /// Composites one row of an element inside <see cref="Bounds"/>, run by run: the runs of its coverage and, per
    /// pixel from the coverage's <see cref="SnapCoverageRow.Start"/>, its color, shape, alpha and mask, read over the
    /// runs only.
    /// </summary>
    /// <param name="coverage">The runs the element covers on the row.</param>
    /// <param name="color">Cs in the layer's blending space, not premultiplied.</param>
    /// <param name="shape">The element's own shape, coverage excluded.</param>
    /// <param name="alpha">The element's own alpha, coverage, mask and constant alpha excluded.</param>
    /// <param name="mask">The soft mask or an image's own mask.</param>
    /// <param name="element">What every row of the element composites with.</param>
    public void ComposeRow(
        in SnapCoverageRow coverage,
        in SnapRowValues color,
        in SnapRowValues shape,
        in SnapRowValues alpha,
        in SnapRowValues mask,
        in SnapElement element)
    {
        int y = coverage.Y;
        int start = coverage.Start;
        int rowCount = coverage.End - start;
        int firstPixel = GetPixelIndex(start, y);
        Span<float> rowGroupShapes = GetGroupShapes(firstPixel, rowCount);
        Span<float> rowGroupAlphas = GetGroupAlphas(firstPixel, rowCount);

        // Opaque where fully covered: the element then replaces the pixels it composites into.
        bool opaque = element.BlendMode.IsNormal()
            && element.ConstantAlpha == 1f
            && alpha.IsOne
            && mask.IsOne;

        MarkPainted(y, start, rowCount);

        foreach (SnapCoverageRun run in coverage.Runs)
        {
            int offset = run.Left - start;
            Span<float> groupShapes = SliceRow(rowGroupShapes, offset, run.Count);
            Span<float> groupAlphas = SliceRow(rowGroupAlphas, offset, run.Count);
            SnapSourceRow source = new(
                y,
                run.Left,
                run.Count,
                color.Slice(offset * _componentCount, run.Count * _componentCount),
                coverage.GetCoverage(run),
                shape.Slice(offset, run.Count),
                alpha.Slice(offset, run.Count),
                mask.Slice(offset, run.Count),
                element.ConstantAlpha,
                element.AlphaIsShape,
                element.KeptComponents);

            ComposeSource(source, element.BlendMode, opaque && run.IsFull, groupShapes, groupAlphas);
        }
    }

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

    /// <summary>
    /// Composites one element over a run of pixels inside <see cref="Bounds"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Compose(in SnapSourceRow row, PdfBlendMode blendMode)
    {
        int firstPixel = GetPixelIndex(row.Left, row.Y);

        MarkPainted(row.Y, row.Left, row.Count);
        ComposeSource(row, blendMode, IsOpaque(row, blendMode), GetGroupShapes(firstPixel, row.Count), GetGroupAlphas(firstPixel, row.Count));
    }

    /// <summary>
    /// Composites a run of an element, <paramref name="opaque"/> when it replaces the pixels it composites into, with
    /// the run's <paramref name="groupShapes"/> and <paramref name="groupAlphas"/>, each empty when the layer does not
    /// keep it.
    /// </summary>
    private void ComposeSource(in SnapSourceRow row, PdfBlendMode blendMode, bool opaque, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        if (row.KeptComponents != 0)
        {
            ComposeOverprint(row, blendMode, opaque, groupShapes, groupAlphas);
        }
        else if (opaque && row.Color.IsConstant && row.Shape.IsOne)
        {
            FillOpaque(row, groupShapes, groupAlphas);
        }
        else
        {
            using SnapLayerRun run = OpenComposedRun(row, opaque);

            ComposeRunValues(row, blendMode, opaque, run.Values, groupShapes, groupAlphas);
        }
    }

    /// <summary>
    /// Sets a run of an opaque element of one color and full shape to its color: the result of compositing it with
    /// Normal whatever the backdrop, its group shape and group alpha 1.
    /// </summary>
    private void FillOpaque(in SnapSourceRow row, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        Span<float> pixel = stackalloc float[_pixelStride];

        row.Color.Values.Slice(0, _componentCount).CopyTo(pixel);
        pixel[_componentCount] = 1f;
        _pixels.Fill(row.Y, row.Left, row.Count, pixel);
        groupShapes.Fill(1f);
        groupAlphas.Fill(1f);
    }

    /// <summary>
    /// Composites an element that overprints (ISO 32000-2 11.7.4): each component it keeps takes as its source color
    /// what the special overprinting blend mode gives it in an implicit non-isolated, non-knockout group,
    /// Cs′ = (1 − αb)·Cs + αb·Cb over the element's backdrop, and the run then composites with its own blend mode.
    /// </summary>
    private void ComposeOverprint(in SnapSourceRow row, PdfBlendMode blendMode, bool opaque, in Span<float> groupShapes, in Span<float> groupAlphas)
    {
        using SnapLayerRun run = _pixels.Open(row.Y, row.Left, row.Count);
        Span<float> results = run.Values;
        Span<float> colors = _scratch.GetOverprintColors(row.Count * _componentCount);

        if (Knockout)
        {
            Span<float> backdrops = _scratch.GetBackdrops(row.Count * _pixelStride);
            ReadInitialBackdrop(row.Y, row.Left, backdrops);
            SnapOverprintCompositing.ComputeOverprintColors(row, backdrops, colors, _componentCount);
        }
        else
        {
            SnapOverprintCompositing.ComputeOverprintColors(row, results, colors, _componentCount);
        }

        SnapSourceRow overprintRow = new(
            row.Y,
            row.Left,
            row.Count,
            new SnapRowValues(colors, false),
            row.Coverage,
            row.Shape,
            row.Alpha,
            row.Mask,
            row.ConstantAlpha,
            row.AlphaIsShape,
            row.KeptComponents);

        ComposeRunValues(overprintRow, blendMode, opaque, results, groupShapes, groupAlphas);
    }

    private void ComposeRunValues(
        in SnapSourceRow row,
        PdfBlendMode blendMode,
        bool opaque,
        in Span<float> results,
        in Span<float> groupShapes,
        in Span<float> groupAlphas)
    {
        if ((!Knockout && blendMode.IsNormal())
            || opaque)
        {
            SnapElementCompositing.ComposeElement(row, results, groupShapes, _componentCount);

            if (!groupAlphas.IsEmpty)
            {
                SnapElementCompositing.AccumulateGroupAlphas(row, groupAlphas);
            }
        }
        else
        {
            ComposeBlended(row, blendMode, results, groupAlphas);

            if (!groupShapes.IsEmpty)
            {
                SnapElementCompositing.AccumulateShapes(row, groupShapes);
            }
        }
    }

    /// <summary>
    /// Returns whether <paramref name="row"/> replaces the pixels it composites into: Normal, with coverage, alpha, mask
    /// and constant alpha 1.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsOpaque(in SnapSourceRow row, PdfBlendMode blendMode)
    {
        return blendMode.IsNormal()
            && row.ConstantAlpha == 1f
            && row.Coverage.IsOne
            && row.Alpha.IsOne
            && row.Mask.IsOne;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SnapLayerRun OpenComposedRun(in SnapSourceRow row, bool opaque)
    {
        if (opaque)
        {
            return _pixels.Overwrite(row.Y, row.Left, row.Count);
        }
        else
        {
            return _pixels.Open(row.Y, row.Left, row.Count);
        }
    }

    private void ComposeBlended(in SnapSourceRow row, PdfBlendMode blendMode, in Span<float> results, in Span<float> groupAlphas)
    {
        if (!Knockout)
        {
            SnapRowValues sourceTerms = GetSourceTerms(row, blendMode, results);
            SnapElementCompositing.ComposeOverResult(row, sourceTerms, results, _componentCount);

            if (!groupAlphas.IsEmpty)
            {
                SnapElementCompositing.AccumulateGroupAlphas(row, groupAlphas);
            }
        }
        else if (_backdropSource == null || groupAlphas.IsEmpty)
        {
            SnapKnockoutCompositing.ComposeKnockoutIsolated(row, results, _componentCount);
        }
        else
        {
            Span<float> backdrops = _scratch.GetBackdrops(row.Count * _pixelStride);
            ReadInitialBackdrop(row.Y, row.Left, backdrops);
            SnapRowValues sourceTerms = GetSourceTerms(row, blendMode, backdrops);
            SnapKnockoutCompositing.ComposeKnockout(row, sourceTerms, backdrops, results, groupAlphas, _componentCount);
        }
    }

    private SnapRowValues GetSourceTerms(in SnapSourceRow row, PdfBlendMode blendMode, in ReadOnlySpan<float> backdrops)
    {
        if (blendMode.IsNormal())
        {
            return row.Color;
        }
        else
        {
            int length = row.Count * _componentCount;
            Span<float> sourceTerms = _scratch.GetSourceTerms(length);
            Span<float> backdropColors = _scratch.GetBackdropColors(length);
            SnapElementCompositing.ComputeSourceTerms(blendMode, row, backdrops, backdropColors, sourceTerms, ColorSpace, _componentCount);

            return new SnapRowValues(sourceTerms, false);
        }
    }
}
