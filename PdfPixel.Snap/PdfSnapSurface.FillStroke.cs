using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Transparency;
using PdfPixel.Text;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    private static readonly PdfTransparencyGroupContext FillStrokeKnockoutGroup = new(null, isolated: false, knockout: true);
    private static readonly PdfTransparencyGroupContext FillStrokeOverprintGroup = new(null, isolated: false, knockout: false);

    /// <summary>
    /// Fills then strokes <paramref name="element"/> as one object (ISO 32000-2 11.7.4.4): straight into the target
    /// when that composites the same, the stroke knocking out the fill otherwise; a fill and stroke overprinting with
    /// one alpha paint opaque Normal in a group composited with the fill paint.
    /// </summary>
    private void DrawFillAndStroke<TElement>(TElement element, PdfPaint fillPaint, PdfPaint strokePaint)
        where TElement : ISnapFillStrokeElement
    {
        if (fillPaint.Overprint && strokePaint.Overprint && fillPaint.Alpha == strokePaint.Alpha)
        {
            if (_state.SoftMask == null && fillPaint.Alpha == 1 && SnapBlendFunctions.IsNormal(fillPaint.BlendMode))
            {
                element.Draw(this, fillPaint);
                element.Draw(this, strokePaint);
            }
            else
            {
                PdfPaint opaqueFillPaint = fillPaint.WithAlpha(1).WithBlendMode(PdfBlendMode.Normal);
                PdfPaint opaqueStrokePaint = strokePaint.WithAlpha(1).WithBlendMode(PdfBlendMode.Normal);

                DrawFillStrokeGroup(element, opaqueFillPaint, opaqueStrokePaint, FillStrokeOverprintGroup, fillPaint, masksElements: false);
            }
        }
        else if (_state.SoftMask == null
            && strokePaint.Alpha == 1
            && SnapBlendFunctions.IsNormal(strokePaint.BlendMode)
            && !strokePaint.Overprint
            && strokePaint.PatternContent == null)
        {
            element.Draw(this, fillPaint);
            element.Draw(this, strokePaint);
        }
        else
        {
            DrawFillStrokeGroup(element, fillPaint, strokePaint, FillStrokeKnockoutGroup, DefaultGroupPaint, masksElements: true);
        }
    }

    /// <summary>
    /// Fills then strokes <paramref name="element"/> into a group of <paramref name="transparencyGroup"/>, under the
    /// clip, and composites it with <paramref name="groupPaint"/>; the soft mask applies to each element when
    /// <paramref name="masksElements"/>, to the group otherwise.
    /// </summary>
    private void DrawFillStrokeGroup<TElement>(
        TElement element,
        PdfPaint fillPaint,
        PdfPaint strokePaint,
        PdfTransparencyGroupContext transparencyGroup,
        PdfPaint groupPaint,
        bool masksElements)
        where TElement : ISnapFillStrokeElement
    {
        if (IsEmpty)
        {
            return;
        }

        PrepareTextObjectDraw(groupPaint);

        PdfIntegerRectangle bounds = GetDrawLimits();

        if (element.Bounds != null)
        {
            bounds = GetContentDeviceBounds(_state.DeviceMatrix, element.Bounds.Value);
        }

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        SnapLayerGroup resolvedGroup = SnapLayerGroup.Resolve(transparencyGroup, _state.Target, _state.DeviceColorMapping);
        using PdfMemoryBlock block = Scratch.MemoryPool.Rent(SnapLayer.GetResultLength(bounds, resolvedGroup), (int)PdfSnapMemoryCategory.Layers);
        using SnapLayer layer = SnapLayer.OpenElement(
            SnapLayer.CreateResult(bounds, resolvedGroup, block.Segment),
            bounds,
            resolvedGroup,
            _state.Target,
            keepsShape: _state.Target.ReadsGroupShape,
            Scratch,
            _cache);

        Save();
        _state.Target = layer;
        _state.SetClip(null);

        if (!masksElements)
        {
            _state.SetSoftMask(null);
        }

        element.Draw(this, fillPaint);
        element.Draw(this, strokePaint);
        Restore();

        Save();

        if (masksElements)
        {
            _state.SetSoftMask(null);
        }

        new SnapRectangleGeometry(this, bounds).Draw(new SnapGroupRowPainter(this, layer, groupPaint), GetDrawLimits());
        Restore();
    }

    /// <summary>
    /// A path or text drawn once with its fill paint and once with its stroke paint.
    /// </summary>
    private interface ISnapFillStrokeElement
    {
        /// <summary>
        /// Gets the extent of the element, stroke included, in user space, or <see langword="null"/> when unknown.
        /// </summary>
        PdfRectangle? Bounds { get; }

        void Draw(PdfSnapSurface surface, PdfPaint paint);
    }

    private readonly struct SnapPathElement : ISnapFillStrokeElement
    {
        private readonly PdfPath _path;

        public SnapPathElement(PdfPath path, PdfRectangle? bounds)
        {
            _path = path;
            Bounds = bounds;
        }

        /// <inheritdoc />
        public PdfRectangle? Bounds { get; }

        /// <inheritdoc />
        public void Draw(PdfSnapSurface surface, PdfPaint paint) => surface.DrawPath(_path, paint, Bounds);
    }

    private readonly struct SnapTextElement : ISnapFillStrokeElement
    {
        private readonly ReadOnlyMemory<ShapedGlyph> _glyphs;
        private readonly PdfMatrix _matrix;

        public SnapTextElement(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, PdfRectangle? bounds)
        {
            _glyphs = glyphs;
            _matrix = matrix;
            Bounds = bounds;
        }

        /// <inheritdoc />
        public PdfRectangle? Bounds { get; }

        /// <inheritdoc />
        public void Draw(PdfSnapSurface surface, PdfPaint paint) => surface.DrawText(_glyphs, _matrix, paint, Bounds);
    }
}
