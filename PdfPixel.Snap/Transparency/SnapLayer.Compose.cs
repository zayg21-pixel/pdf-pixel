using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap.Transparency;

internal sealed partial class SnapLayer
{
    /// <summary>
    /// Composites one element over a run of pixels inside <see cref="Bounds"/>.
    /// </summary>
    public void Compose(in SnapSourceRow row, PdfBlendMode blendMode)
    {
        int firstPixel = GetPixelIndex(row.Left, row.Y);
        Span<float> groupShapes = GetGroupShapes(firstPixel, row.Count);

        MarkPainted(row.Y, row.Left, row.Count);

        if (row.KeptComponents != 0)
        {
            ComposeOverprint(row, blendMode, firstPixel, groupShapes);
        }
        else if (IsOpaque(row, blendMode) && row.Color.IsConstant && row.Shape.IsOne)
        {
            FillOpaque(row, firstPixel, groupShapes);
        }
        else
        {
            ComposeRun(row, blendMode, firstPixel, groupShapes);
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
            PdfPaint groupPaint = paint
                .WithColorSpace(group.ColorSpace)
                .WithColorConversion(paint.RenderingIntent, paint.UseBlackPointCompensation, null);

            converter = GetConverter(groupPaint, group.DeviceColorMapping, group.SpotColorants);
        }

        return converter;
    }

    /// <summary>
    /// Composites a run of a closed group into this layer as one element (11.4.8), within what the group's elements
    /// painted on the row.
    /// </summary>
    public void ComposeGroupRow(
        int y,
        int left,
        int count,
        SnapLayer group,
        SnapColorConverter? converter,
        in SnapRowValues coverage,
        in SnapRowValues mask,
        PdfPaint paint)
    {
        PdfIntegerRectangle groupRow = group._elementRows.GetRow(y);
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

        if (converter == null && !Knockout && SnapBlendFunctions.IsNormal(paint.BlendMode))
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
        PdfIntegerRectangle groupRow = group._elementRows.GetRow(y);
        int start = Math.Max(left, groupRow.Left);
        int end = Math.Min(left + count, groupRow.Right);

        MarkPainted(y, left, count);
        GetGroupShapes(firstPixel, count).Fill(1f);

        if (_groupAlpha != null)
        {
            AsFloats(_groupAlpha.Value, firstPixel, count).Fill(1f);
        }

        if (groupRow.IsEmpty || end <= start)
        {
            _pixels.Fill(y, left, count, backdrop);
        }
        else
        {
            int runCount = end - start;
            using SnapLayerRun run = _pixels.Overwrite(y, left, count);
            Span<float> results = run.Values;

            for (int index = 0; index < count; index++)
            {
                backdrop.CopyTo(results.Slice(index * _pixelStride, _pixelStride));
            }

            Span<float> runResults = results.Slice((start - left) * _pixelStride, runCount * _pixelStride);
            ReadOnlySpan<float> groupValues = group.ReadRow(y, start, runCount);
            SnapRowValues shapes = SnapRowValues.One;

            if (group.KeepsShape)
            {
                shapes = new SnapRowValues(group.ReadShapeRow(y, start, runCount), false);
            }

            if (converter == null)
            {
                SnapSourceRow row = new(y, start, runCount, SnapRowValues.One, SnapRowValues.One, shapes, SnapRowValues.One, SnapRowValues.One, paint.Alpha, paint.AlphaIsShape, keptComponents: 0);
                SnapGroupCompositing.ComposeGroup(row, groupValues, runResults, Span<float>.Empty, Span<float>.Empty, _componentCount);
            }
            else
            {
                Span<float> sourceColors = _scratch.GetSourceColors(runCount * _componentCount);
                Span<float> sourceAlphas = _scratch.GetSourceAlphas(runCount);

                SplitGroupRow(group, converter, groupValues, sourceColors, sourceAlphas, runCount);

                SnapRowValues colors = new(sourceColors, false);
                SnapRowValues alphas = new(sourceAlphas, false);
                SnapSourceRow row = new(y, start, runCount, colors, SnapRowValues.One, shapes, alphas, SnapRowValues.One, paint.Alpha, paint.AlphaIsShape, keptComponents: 0);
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
        Span<float> groupAlphas = Span<float>.Empty;

        if (_groupAlpha != null)
        {
            groupAlphas = AsFloats(_groupAlpha.Value, firstPixel, runCount);
        }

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
    /// Sets a run of an opaque element of one color and full shape to its color: the result of compositing it with
    /// Normal whatever the backdrop, its group shape and group alpha 1.
    /// </summary>
    private void FillOpaque(in SnapSourceRow row, int firstPixel, in Span<float> groupShapes)
    {
        Span<float> pixel = stackalloc float[_pixelStride];

        row.Color.Values.Slice(0, _componentCount).CopyTo(pixel);
        pixel[_componentCount] = 1f;
        _pixels.Fill(row.Y, row.Left, row.Count, pixel);
        groupShapes.Fill(1f);

        if (_groupAlpha != null)
        {
            AsFloats(_groupAlpha.Value, firstPixel, row.Count).Fill(1f);
        }
    }

    private void ComposeRun(in SnapSourceRow row, PdfBlendMode blendMode, int firstPixel, in Span<float> groupShapes)
    {
        using SnapLayerRun run = OpenComposedRun(row, blendMode);

        ComposeRunValues(row, blendMode, firstPixel, run.Values, groupShapes);
    }

    /// <summary>
    /// Composites an element that overprints (ISO 32000-2 11.7.4): each component it keeps takes as its source color
    /// what the special overprinting blend mode gives it in an implicit non-isolated, non-knockout group,
    /// Cs′ = (1 − αb)·Cs + αb·Cb over the element's backdrop, and the run then composites with its own blend mode.
    /// </summary>
    private void ComposeOverprint(in SnapSourceRow row, PdfBlendMode blendMode, int firstPixel, in Span<float> groupShapes)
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

        ComposeRunValues(overprintRow, blendMode, firstPixel, results, groupShapes);
    }

    private void ComposeRunValues(in SnapSourceRow row, PdfBlendMode blendMode, int firstPixel, in Span<float> results, in Span<float> groupShapes)
    {
        int count = row.Count;

        if ((!Knockout && SnapBlendFunctions.IsNormal(blendMode))
            || IsOpaque(row, blendMode))
        {
            SnapElementCompositing.ComposeElement(row, results, groupShapes, _componentCount);

            if (_groupAlpha != null)
            {
                SnapElementCompositing.AccumulateGroupAlphas(row, AsFloats(_groupAlpha.Value, firstPixel, count));
            }
        }
        else
        {
            ComposeBlended(row, blendMode, firstPixel, results);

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
    private bool IsOpaque(in SnapSourceRow row, PdfBlendMode blendMode)
    {
        return SnapBlendFunctions.IsNormal(blendMode)
            && row.ConstantAlpha == 1f
            && row.Coverage.IsOne
            && row.Alpha.IsOne
            && row.Mask.IsOne;
    }

    private SnapLayerRun OpenComposedRun(in SnapSourceRow row, PdfBlendMode blendMode)
    {
        if (IsOpaque(row, blendMode))
        {
            return _pixels.Overwrite(row.Y, row.Left, row.Count);
        }
        else
        {
            return _pixels.Open(row.Y, row.Left, row.Count);
        }
    }

    private void ComposeBlended(in SnapSourceRow row, PdfBlendMode blendMode, int firstPixel, in Span<float> results)
    {
        int count = row.Count;

        if (!Knockout)
        {
            SnapRowValues sourceTerms = GetSourceTerms(row, blendMode, results);
            SnapElementCompositing.ComposeOverResult(row, sourceTerms, results, _componentCount);

            if (_groupAlpha != null)
            {
                SnapElementCompositing.AccumulateGroupAlphas(row, AsFloats(_groupAlpha.Value, firstPixel, count));
            }
        }
        else if (_backdropSource == null || _groupAlpha == null)
        {
            SnapKnockoutCompositing.ComposeKnockoutIsolated(row, results, _componentCount);
        }
        else
        {
            Span<float> backdrops = _scratch.GetBackdrops(count * _pixelStride);
            ReadInitialBackdrop(row.Y, row.Left, backdrops);
            SnapRowValues sourceTerms = GetSourceTerms(row, blendMode, backdrops);
            SnapKnockoutCompositing.ComposeKnockout(row, sourceTerms, backdrops, results, AsFloats(_groupAlpha.Value, firstPixel, count), _componentCount);
        }
    }

    private SnapRowValues GetSourceTerms(in SnapSourceRow row, PdfBlendMode blendMode, in ReadOnlySpan<float> backdrops)
    {
        if (SnapBlendFunctions.IsNormal(blendMode))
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
