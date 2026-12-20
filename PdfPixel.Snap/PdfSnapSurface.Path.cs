using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Geometry.PathOperations;
using PdfPixel.Snap.Clipping;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    // Relative difference below which a pen's two axis widths are treated as one.
    private const float PenUniformityTolerance = 0.01f;

    // A fill without area is stroked with the hairline pen: line width 0, one output pixel wide.
    private static readonly PdfStrokeStyle HairlineStrokeStyle = new PdfStrokeStyle().WithLineWidth(0f);

    /// <summary>
    /// Fills or strokes <paramref name="path"/>, or intersects the clip with the area it fills, as the style of
    /// <paramref name="paint"/> says.
    /// </summary>
    /// <param name="path">The path in current user space.</param>
    /// <param name="paint">The paint the path is drawn with.</param>
    public void DrawPath(PdfPath path, PdfPaint paint)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        PdfRectangle bounds;

        if (paint.Style == PdfPaintStyle.Stroke)
        {
            bounds = path.GetStrokeBounds(paint.RequireStrokeStyle());
        }
        else
        {
            bounds = path.GetBounds();
        }

        DrawPath(path, paint, bounds);
    }

    /// <summary>
    /// Fills or strokes <paramref name="rectangle"/>, or intersects the clip with the area it fills, as the style of
    /// <paramref name="paint"/> says.
    /// </summary>
    /// <param name="rectangle">The rectangle in current user space.</param>
    /// <param name="paint">The paint the rectangle is drawn with.</param>
    public void DrawRectangle(in PdfRectangle rectangle, PdfPaint paint)
    {
        PdfPathBuilder builder = new();
        builder.AddRect(rectangle);

        DrawPath(builder.ToPath(), paint);
    }

    /// <summary>
    /// Draws <paramref name="path"/>, or clips to it with a clip paint; a clip is never skipped for lying outside the
    /// draw limits, as it still clips everything away.
    /// </summary>
    private void DrawPath(PdfPath path, PdfPaint paint, PdfRectangle? bounds)
    {
        if (IsEmpty)
        {
            return;
        }

        if (paint.Style == PdfPaintStyle.Clip)
        {
            ApplyClip(path, _state.DeviceMatrix);
        }
        else if (bounds == null || !IsOutsideDrawLimits(bounds.Value))
        {
            PrepareTextObjectDraw(paint);

            PdfPath outline = GetDrawingOutline(path, paint);

            DrawOutline(outline, snapsRectangle: !IsType3GlyphContent(), paint);
        }
    }

    /// <summary>
    /// Intersects the clip with the area <paramref name="outline"/> fills under <paramref name="deviceMatrix"/>; an
    /// axis-aligned rectangle clips to whole pixels, without rasterizing within a rectangle clip, except in Type 3 glyph
    /// content.
    /// </summary>
    private void ApplyClip(PdfPath outline, in PdfMatrix deviceMatrix)
    {
        SnapClip? current = _state.Clip;
        PdfIntegerRectangle? pixels = null;

        if (current == null)
        {
            current = SnapClip.CreateRectangle(_state.Target.Bounds);
        }

        if (!IsType3GlyphContent())
        {
            pixels = PdfSnapGrid.GetShapePixels(outline, deviceMatrix);
        }

        if (pixels != null && current.IsRectangle)
        {
            _state.SetClip(SnapClip.IntersectRectangle(current, pixels.Value));
        }
        else if (pixels != null)
        {
            _state.SetClip(SnapClip.Intersect(current, new SnapRectangleSource(Rasterizer, pixels.Value, current.Bounds), Scratch.MemoryPool));
        }
        else
        {
            SnapEdgeList edges = Rasterizer.StartOutline();
            edges.AddPath(outline, deviceMatrix);
            SnapOutlineSource source = new(Rasterizer, edges, outline.FillType, _executionContext.Parameters.Antialias, current.Bounds);

            _state.SetClip(SnapClip.Intersect(current, source, Scratch.MemoryPool));
        }
    }

    /// <summary>
    /// Returns the outline to fill: the stroke outline for a stroke, a hairline for a fill without area, otherwise
    /// <paramref name="path"/>.
    /// </summary>
    private PdfPath GetDrawingOutline(PdfPath path, PdfPaint paint)
    {
        if (paint.Style == PdfPaintStyle.Stroke)
        {
            return BuildStrokeOutline(path, paint.RequireStrokeStyle());
        }

        PdfRectangle bounds = path.GetBounds();

        if (!path.IsEmpty && (bounds.Width == 0 || bounds.Height == 0))
        {
            return BuildStrokeOutline(path, HairlineStrokeStyle);
        }

        return path;
    }

    /// <summary>
    /// Builds the stroke outline of <paramref name="path"/> with a pen never thinner than one output pixel.
    /// </summary>
    private PdfPath BuildStrokeOutline(PdfPath path, PdfStrokeStyle strokeStyle)
    {
        (float penWidth, PdfMatrix penMatrix) = GetStrokePen(strokeStyle.LineWidth);

        return PdfStrokeOutlineBuilder.BuildOutline(path, strokeStyle.WithLineWidth(penWidth), penMatrix, _state.DeviceMatrix, PdfSnapGrid.FlatnessTolerance);
    }

    /// <summary>
    /// Returns the pen a stroke of <paramref name="lineWidth"/> is drawn with as its mark lands on the device pixels: the
    /// outline width, and the matrix shaping the pen, identity for a circular pen and a scaling for an elliptical one. A
    /// pen covering less than one device pixel along an axis is widened to cover exactly one, so a line width of zero or
    /// less, the PDF hairline, is one device pixel on both axes.
    /// </summary>
    private (float Width, PdfMatrix Matrix) GetStrokePen(float lineWidth)
    {
        PdfSize deviceScale = PdfSnapGrid.GetDeviceAxisLengths(_state.DeviceMatrix);

        if (deviceScale.Width <= 0 || deviceScale.Height <= 0)
        {
            return ((lineWidth > 0) ? lineWidth : 1f, PdfMatrix.Identity);
        }

        float widthX = (lineWidth * deviceScale.Width < 1f) ? 1f / deviceScale.Width : lineWidth;
        float widthY = (lineWidth * deviceScale.Height < 1f) ? 1f / deviceScale.Height : lineWidth;
        float wider = MathF.Max(widthX, widthY);

        if (MathF.Abs(widthX - widthY) <= PenUniformityTolerance * wider)
        {
            widthX = wider;
            widthY = wider;
        }

        // The shared width is a circular pen; the matrix carries the excess of the wider axis.
        float sharedWidth = MathF.Min(widthX, widthY);

        return (sharedWidth, PdfMatrix.CreateScale(widthX / sharedWidth, widthY / sharedWidth));
    }

    private void DrawOutline(PdfPath outline, bool snapsRectangle, PdfPaint paint)
        => DrawWithPaint(new SnapOutlineGeometry(this, outline, snapsRectangle), paint);

    private readonly struct SnapOutlineGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly PdfPath _outline;

        public SnapOutlineGeometry(PdfSnapSurface surface, PdfPath outline, bool snapsRectangle)
        {
            _surface = surface;
            _outline = outline;
            Bounds = surface.GetDeviceBounds(outline.GetBounds());

            if (snapsRectangle)
            {
                WholePixels = PdfSnapGrid.GetShapePixels(outline, surface._state.DeviceMatrix);
            }
        }

        /// <inheritdoc />
        public PdfIntegerRectangle Bounds { get; }

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels { get; }

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
            where TPainter : ISnapRowPainter
        {
            if (WholePixels != null)
            {
                _surface.Draw(new SnapRectangleSource(_surface.Rasterizer, WholePixels.Value, limits), painter);
            }
            else
            {
                _surface.DrawShape(_outline, snapsRectangle: false, _surface._executionContext.Parameters.Antialias, limits, painter);
            }
        }
    }
}
