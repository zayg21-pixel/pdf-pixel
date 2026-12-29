using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using PdfPixel.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    /// <summary>
    /// Sets the soft mask, drawn at once within the draw limits it was set in.
    /// </summary>
    private void SetSoftMask(PdfSoftMaskSource source)
    {
        if (IsEmpty)
        {
            return;
        }

        PdfIntegerRectangle bounds = GetContentBounds(source.Bounds, _state.DeviceMatrix, GetDrawLimits());

        _state.SetSoftMask(DrawSoftMask(source, bounds, GetOutsideMaskValue(source)));
    }

    /// <summary>
    /// Returns a soft mask's value outside its group's bounding box (ISO 32000-2 11.6.5.2): the backdrop's luminosity, or
    /// no alpha, through the transfer function.
    /// </summary>
    private static float GetOutsideMaskValue(PdfSoftMaskSource source)
    {
        PdfPaint? backdropPaint = source.BackdropPaint;

        if (backdropPaint != null)
        {
            return GetMaskValue(source, backdropPaint.ColorSpace, backdropPaint.Color.Components.Span, 1);
        }
        else
        {
            return GetMaskValue(source, PdfDeviceGrayColorSpaceConverter.Instance, ReadOnlySpan<float>.Empty, 0);
        }
    }

    private SnapRowValues GetSoftMaskRow(SnapSoftMask mask, int y, int left, int count)
    {
        Span<float> maskValues = mask.Values;
        PdfIntegerRectangle bounds = mask.Bounds;
        int start = Math.Max(left, bounds.Left);
        int end = Math.Min(left + count, bounds.Right);
        bool insideRow = y >= bounds.Top && y < bounds.Bottom;

        if (insideRow && start == left && end == left + count)
        {
            return new SnapRowValues(maskValues.Slice(((y - bounds.Top) * bounds.Width) + (left - bounds.Left), count), false);
        }
        else
        {
            Span<float> values = Scratch.GetRowMask(count);
            values.Fill(mask.OutsideValue);

            if (insideRow && end > start)
            {
                maskValues.Slice(((y - bounds.Top) * bounds.Width) + (start - bounds.Left), end - start).CopyTo(values.Slice(start - left));
            }

            return new SnapRowValues(values, false);
        }
    }

    /// <summary>
    /// Draws the mask group (ISO 32000-2 11.6.5.2) into a layer over <paramref name="bounds"/> and returns its values
    /// over the pixels it painted.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private SnapSoftMask DrawSoftMask(PdfSoftMaskSource source, in PdfIntegerRectangle bounds, float outsideValue)
    {
        if (!bounds.HasArea)
        {
            return new SnapSoftMask(PdfIntegerRectangle.Empty, outsideValue, Scratch);
        }

        PdfTransparencyGroupContext maskGroup = new(source.Group.TransparencyGroup?.ColorSpace, isolated: true, knockout: false);
        SnapLayerGroup resolvedGroup = SnapLayerGroup.ResolveRoot(maskGroup, _state.Host.DefaultColorSpaces, _contentColorMapping);
        using PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(bounds, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
        block.Span.Clear();
        using SnapLayer layer = SnapLayer.OpenCanvas(
            SnapLayer.CreateResult(bounds, resolvedGroup, block.Segment),
            bounds,
            resolvedGroup,
            PdfIntegerRectangle.Empty,
            Scratch,
            _cache);

        // A mask group has no parent group, so the color spaces of the groups the mask is set in do not reach it.
        BeginLocalDrawing(layer, _state.DeviceMatrix, _contentColorMapping, _state.VisibleRegion);

        try
        {
            DrawSoftMaskGroup(source);
        }
        finally
        {
            EndLocalDrawing();
        }

        return CreateSoftMask(source, layer, outsideValue);
    }

    /// <summary>
    /// Returns the values of the mask group drawn into <paramref name="layer"/> over the pixels it painted.
    /// </summary>
    private SnapSoftMask CreateSoftMask(PdfSoftMaskSource source, SnapLayer layer, float outsideValue)
    {
        PdfIntegerRectangle painted = layer.PaintedBounds;
        SnapSoftMask mask = new(painted, outsideValue, Scratch);

        try
        {
            if (painted.Width > 0)
            {
                WriteMaskValues(source, layer, painted, mask);
            }
        }
        catch
        {
            mask.Dispose();
            throw;
        }

        return mask;
    }

    private void WriteMaskValues(PdfSoftMaskSource source, SnapLayer layer, in PdfIntegerRectangle painted, SnapSoftMask mask)
    {
        PdfIntegerRectangle layerBounds = layer.Bounds;
        PdfIntegerRectangle resultPixels = painted.Offset(-layerBounds.Left, -layerBounds.Top);
        SnapResultRows rows = new(layer.Result, resultPixels);
        IPdfImageRowProcessingStep[] steps = GetMaskValueSteps(source, layer.ColorSpace);
        using PdfMemoryBlock buffer = Scratch.MemoryPool.Rent(PdfImageRowProcessingPipeline.GetBufferLength(steps, rows.RowLength), (int)PdfSnapMemoryCategory.ImageRows);
        PdfImageRowProcessingPipeline pipeline = new(rows, steps, mask, buffer);

        pipeline.ProcessUntilRow(rows.RowCount - 1);
    }

    private static IPdfImageRowProcessingStep[] GetMaskValueSteps(PdfSoftMaskSource source, PdfColorSpaceConverter colorSpace)
    {
        IPdfImageRowProcessingStep valueStep;

        if (source.Subtype == PdfSoftMaskSubtype.Luminosity)
        {
            valueStep = new SnapLuminosityRowStep(colorSpace.GetBlendingColorModel());
        }
        else
        {
            valueStep = new SnapAlphaRowStep(colorSpace.Components);
        }

        if (source.TransferFunction != null && !source.TransferFunction.IsIdentity)
        {
            return new IPdfImageRowProcessingStep[] { valueStep, new SnapTransferRowStep(source.TransferFunction) };
        }
        else
        {
            return new IPdfImageRowProcessingStep[] { valueStep };
        }
    }

    /// <summary>
    /// Draws a soft mask's backdrop, when it has one, then its group clipped to its bounding box.
    /// </summary>
    private void DrawSoftMaskGroup(PdfSoftMaskSource source)
    {
        PdfIntegerRectangle rootBounds = _state.Target.Bounds;

        if (source.BackdropPaint != null)
        {
            float[] backdropColor = GetSourceColor();
            float backdropAlpha = ResolveColor(source.BackdropPaint, backdropColor);
            SnapSolidRowPainter backdropPainter = new(this, backdropColor, backdropAlpha, source.BackdropPaint, keptComponents: 0);
            Draw(new SnapRectangleSource(rootBounds, GetDrawLimits()), backdropPainter);
        }

        PdfGroup group = source.Group;
        PdfTransparencyGroupContext transparencyGroup = source.TransparencyGroup;
        PdfMatrix placement = _state.DeviceMatrix;
        PdfPathBuilder builder = new();
        builder.AddRect(source.BoundingBox);

        Save();
        ApplyClip(builder.ToPath(), placement.PreConcat(group.Matrix));

        PdfIntegerRectangle bounds = GetDeviceBounds(group.Matrix.MapRect(source.BoundingBox));
        SnapLayerGroup resolvedGroup = ResolveGroup(transparencyGroup);
        DrawHostWithPaint(new SnapRectangleGeometry(this, bounds), DefaultGroupPaint, source, resolvedGroup, placement, tintPaint: null, backdropPaint: null);

        Restore();
    }

    private static float GetMaskValue(PdfSoftMaskSource source, PdfColorSpaceConverter colorSpace, in ReadOnlySpan<float> color, float alpha)
    {
        float value = (source.Subtype == PdfSoftMaskSubtype.Luminosity)
            ? alpha * colorSpace.GetLuminosity(color)
            : alpha;

        if (source.TransferFunction != null && !source.TransferFunction.IsIdentity)
        {
            value = source.TransferFunction.TransferGray(value);
        }

        return Math.Max(0, Math.Min(1, value));
    }
}
