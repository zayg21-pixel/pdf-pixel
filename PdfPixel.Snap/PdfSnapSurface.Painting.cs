using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Rendering;
using PdfPixel.Snap.Clipping;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    internal SnapLayer Target
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _state.Target;
    }

    internal int ComponentCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _state.Target.ComponentCount;
    }

    /// <summary>
    /// Gets the pixels drawing can reach: the current group within the current clip.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PdfIntegerRectangle GetDrawLimits()
    {
        return (_state.Clip != null)
            ? PdfIntegerRectangle.Intersect(_state.Target.Bounds, _state.Clip.Bounds)
            : _state.Target.Bounds;
    }

    private PdfIntegerRectangle GetDeviceBounds(in PdfRectangle userBounds)
        => PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(_state.DeviceMatrix.MapRect(userBounds)), GetDrawLimits());

    /// <summary>
    /// Returns the device pixels of <paramref name="bounds"/>, placed by <paramref name="matrix"/>, padded by one pixel
    /// for hairlines and shapes or images grown to a pixel, within the draw limits.
    /// </summary>
    private PdfIntegerRectangle GetContentDeviceBounds(in PdfMatrix matrix, in PdfRectangle bounds)
    {
        PdfIntegerRectangle deviceBounds = PdfSnapGrid.RoundOut(matrix.MapRect(bounds));

        return PdfIntegerRectangle.Intersect(deviceBounds.Inflate(1), GetDrawLimits());
    }

    /// <summary>
    /// Returns the part of <paramref name="geometryBounds"/> content within <paramref name="bounds"/>, placed by
    /// <paramref name="placement"/>, reaches; all of it when the content is unbounded.
    /// </summary>
    private PdfIntegerRectangle GetContentBounds(PdfRectangle? bounds, in PdfMatrix placement, in PdfIntegerRectangle geometryBounds)
    {
        if (bounds != null)
        {
            return PdfIntegerRectangle.Intersect(geometryBounds, GetContentDeviceBounds(placement, bounds.Value));
        }
        else
        {
            return geometryBounds;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Span<float> GetRowColors(int count) => Scratch.GetRowColors(count * ComponentCount);

    /// <summary>
    /// Returns the buffer an element's color is written to, at least <see cref="ComponentCount"/> long.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float[] GetSourceColor()
    {
        if (_sourceColor.Length < ComponentCount)
        {
            _sourceColor = new float[ComponentCount];
        }

        return _sourceColor;
    }

    /// <summary>
    /// Returns the buffer the color of a paint taken by an image is written to, at least <see cref="ComponentCount"/>
    /// long.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float[] GetGroupColor()
    {
        if (_groupColor.Length < ComponentCount)
        {
            _groupColor = new float[ComponentCount];
        }

        return _groupColor;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Span<float> GetRowObjectShapes(int count) => Scratch.GetRowObjectShapes(count);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Span<float> GetRowAlphas(int count) => Scratch.GetRowAlphas(count);

    /// <summary>
    /// Composites a row of an elementary object into the current group with the soft mask in effect; the values are
    /// given per pixel from the row's <see cref="SnapCoverageRow.Start"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void PaintRow(
        in SnapCoverageRow coverage,
        in SnapRowValues colors,
        in SnapRowValues shapes,
        in SnapRowValues alphas,
        in SnapElement element)
    {
        _state.Target.ComposeRow(coverage, colors, shapes, alphas, GetMaskRow(coverage), element);
    }

    /// <summary>
    /// Returns the target components an element painted in colors converted by <paramref name="converter"/> leaves to
    /// the backdrop (ISO 32000-2 11.7.4): when overprint is applied, those its colorants do not name.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ulong GetKeptComponents(PdfPaint paint, SnapColorConverter converter)
    {
        if (_executionContext.Parameters.ApplyOverprint && paint.Overprint)
        {
            return converter.UnpaintedComponents;
        }
        else
        {
            return 0;
        }
    }

    /// <summary>
    /// Returns the target components an element painted in the paint's color, or the tint's, leaves to the backdrop
    /// (ISO 32000-2 8.6.7, 11.7.4): under overprint, those its colorants do not name and, in the nonzero overprint
    /// mode, those at 0.0 in the DeviceCMYK color it paints in.
    /// </summary>
    private ulong GetColorKeptComponents(PdfPaint paint)
    {
        PdfPaint colorPaint = GetColorPaint(paint);
        SnapColorConverter converter = GetTargetConverter(colorPaint);
        ulong keptComponents = GetKeptComponents(colorPaint, converter);

        if (_executionContext.Parameters.ApplyOverprint && colorPaint.Overprint && colorPaint.OverprintMode == PdfOverprintMode.NonZero)
        {
            keptComponents |= converter.GetZeroTintComponents(colorPaint.Color.Components.Span);
        }

        return keptComponents;
    }

    /// <summary>
    /// Returns the soft mask values over the runs of <paramref name="coverage"/>, from its
    /// <see cref="SnapCoverageRow.Start"/>, 1 when no soft mask is in effect.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SnapRowValues GetMaskRow(in SnapCoverageRow coverage)
    {
        int start = coverage.Start;

        return GetMaskRow(coverage.Y, start, coverage.End - start);
    }

    /// <summary>
    /// Returns the soft mask values over a run, 1 when no soft mask is in effect.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SnapRowValues GetMaskRow(int y, int left, int count)
    {
        if (_state.SoftMask == null)
        {
            return SnapRowValues.One;
        }
        else
        {
            return GetSoftMaskRow(_state.SoftMask, y, left, count);
        }
    }

    /// <summary>
    /// Returns the paint whose color an element painted with <paramref name="paint"/> takes: the tint when one is in
    /// effect.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PdfPaint GetColorPaint(PdfPaint paint)
    {
        PdfPaint? tintPaint = _state.Host.TintPaint;

        if (tintPaint == null)
        {
            return paint;
        }
        else
        {
            return tintPaint;
        }
    }

    /// <summary>
    /// Returns the converter of <paramref name="paint"/> into the target, its device colors interpreted in the host's
    /// mapping, with the paint's transfer function when transfer functions are applied and it changes a value.
    /// </summary>
    private SnapColorConverter GetTargetConverter(PdfPaint paint)
    {
        PdfTransferFunction? transferFunction = null;

        // Deliberate deviation from the spec. ISO 32000-2 (11.7.5.2) applies the transfer function once to the final
        // color, only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask, also in every
        // ancestor group), and the page's default elsewhere, so an object at alpha 0.99 loses its curve entirely.
        // Acrobat in the browser applies it to each object's color as it is painted, before compositing, transparent
        // and soft-masked objects included, and the desktop Acrobat does not apply it at all; the color is adjusted
        // the way its curve says, then composited like any other color (PdfPixel.Tests/Snap/SnapTransferFunctionTest.pdf).
        if (_executionContext.Parameters.ApplyTransferFunction
            && paint.TransferFunction != null
            && !paint.TransferFunction.IsIdentity)
        {
            transferFunction = paint.TransferFunction;
        }

        return _state.Target.GetConverter(paint, _state.Host.DeviceColorMapping, transferFunction);
    }

    /// <summary>
    /// Writes the paint's color in the target's color space and returns its alpha; under a tint the color comes from
    /// the tint.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float ResolveColor(PdfPaint paint, in Span<float> color)
    {
        PdfPaint? tintPaint = _state.Host.TintPaint;

        if (tintPaint != null)
        {
            return (ConvertPaintColor(tintPaint, color) > 0) ? paint.Alpha : 0;
        }
        else
        {
            return ConvertPaintColor(paint, color);
        }
    }

    /// <summary>
    /// Returns whether the color of <paramref name="colorPaint"/>, a paint without a pattern, marks nothing: in the
    /// Pattern color space (ISO 32000-2, Table 73) or a None color space.
    /// </summary>
    private static bool PaintsNothing(PdfPaint colorPaint)
        => colorPaint.ColorSpace is PdfPatternColorSpaceConverter || colorPaint.ColorSpace.MarksNothing();

    /// <summary>
    /// Writes the color of <paramref name="paint"/> in the target's color space and returns its alpha.
    /// </summary>
    private float ConvertPaintColor(PdfPaint paint, in Span<float> color)
    {
        SnapColorConverter converter = GetTargetConverter(paint);
        ReadOnlySpan<float> components = paint.Color.Components.Span;
        Span<float> source = stackalloc float[Math.Max(1, converter.SourceComponentCount)];

        source.Clear();
        components.Slice(0, Math.Min(components.Length, converter.SourceComponentCount)).CopyTo(source);
        converter.Convert(ref MemoryMarshal.GetReference(source), ref MemoryMarshal.GetReference(color));

        return paint.Alpha;
    }

    private void DrawShape<TPainter>(PdfPath outline, bool snapsRectangle, bool areaCoverage, in PdfIntegerRectangle limits, TPainter painter)
        where TPainter : ISnapRowPainter
    {
        PdfMatrix deviceMatrix = _state.DeviceMatrix;
        PdfIntegerRectangle? pixels = null;

        if (snapsRectangle)
        {
            pixels = PdfSnapGrid.GetShapePixels(outline, deviceMatrix);
        }

        if (pixels != null)
        {
            Draw(new SnapRectangleSource(pixels.Value, limits), painter);
        }
        else
        {
            SnapEdgeList edges = Rasterizer.StartOutline();
            edges.AddPath(outline, deviceMatrix);
            Draw(new SnapOutlineSource(Rasterizer, edges, outline.FillType, areaCoverage, limits), painter);
        }
    }

    /// <summary>
    /// Draws the coverage of <paramref name="source"/> within the clip, handing each row to <paramref name="painter"/>.
    /// </summary>
    private void Draw<TSource, TPainter>(TSource source, TPainter painter)
        where TSource : ISnapCoverageSource
        where TPainter : ISnapRowPainter
    {
        SnapRowPainterSink<TPainter> rowSink = new(painter);

        if (_state.Clip == null || _state.Clip.IsRectangle)
        {
            source.Rasterize(ref rowSink);
        }
        else
        {
            using PdfMemoryBlock clipRow = Scratch.MemoryPool.Rent(SnapClipRuns.GetRowLength(_state.Clip.Bounds.Width), (int)PdfSnapMemoryCategory.Rasterization);
            SnapClippedCoverageSink<SnapRowPainterSink<TPainter>> clippedSink = new(_state.Clip, clipRow, rowSink);
            source.Rasterize(ref clippedSink);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="userBounds"/>, widened past what a hairline pen may add, cannot reach the draw
    /// limits.
    /// </summary>
    private bool IsOutsideDrawLimits(in PdfRectangle userBounds)
    {
        PdfIntegerRectangle limits = GetDrawLimits();

        if (!limits.HasArea)
        {
            return true;
        }

        PdfRectangle deviceBounds = _state.DeviceMatrix.MapRect(userBounds);

        return deviceBounds.Right + DrawLimitsMargin < limits.Left
            || deviceBounds.Left - DrawLimitsMargin > limits.Right
            || deviceBounds.Bottom + DrawLimitsMargin < limits.Top
            || deviceBounds.Top - DrawLimitsMargin > limits.Bottom;
    }
}
