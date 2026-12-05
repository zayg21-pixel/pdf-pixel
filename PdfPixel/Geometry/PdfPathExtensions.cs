using PdfPixel.Color.Paint;
using PdfPixel.Geometry.PathOperations;
using System;
using System.Numerics;

namespace PdfPixel.Geometry;

/// <summary>
/// Convenience shape-building extensions for <see cref="PdfPathBuilder"/>. These shapes have no direct PDF
/// content-stream operator equivalent, so curved shapes are expanded into cubic Bézier
/// segments using the standard cubic Bézier circle/arc approximation.
/// </summary>
public static class PdfPathExtensions
{
    private const float OvalKappa = 0.5522847498f;
    private const float SquareCapReach = 1.4142135624f;

    /// <summary>
    /// Computes a loose bounding rectangle for <paramref name="path"/> stroked with <paramref name="strokePaint"/>:
    /// <see cref="PdfPath.GetBounds"/> inflated by half the line width (further inflated for miter joins,
    /// since their tips can extend past a plain half-width inflation). Used for pattern tiling, where an
    /// over-estimate is harmless but an under-estimate would drop visible tiles.
    /// </summary>
    public static PdfRectangle GetStrokeBounds(this PdfPath path, PdfPaint strokePaint)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        return path.GetBounds().InflateForStroke(strokePaint);
    }

    /// <summary>
    /// Grows <paramref name="bounds"/> by the reach a stroke with <paramref name="strokePaint"/> adds beyond
    /// the geometry it follows, so the result covers the stroked shape rather than its centre line.
    /// </summary>
    public static PdfRectangle InflateForStroke(this in PdfRectangle bounds, PdfPaint strokePaint)
    {
        if (strokePaint == null)
        {
            throw new ArgumentNullException(nameof(strokePaint));
        }

        return bounds.InflateForStroke(strokePaint.RequireStrokeStyle());
    }

    /// <summary>
    /// Grows <paramref name="bounds"/> by the reach a stroke with <paramref name="strokeStyle"/> adds beyond
    /// the geometry it follows, so the result covers the stroked shape rather than its centre line. A square cap
    /// reaches half the line width times √2 past an endpoint along each axis when the line is diagonal.
    /// </summary>
    public static PdfRectangle InflateForStroke(this in PdfRectangle bounds, PdfStrokeStyle strokeStyle)
    {
        if (strokeStyle == null)
        {
            throw new ArgumentNullException(nameof(strokeStyle));
        }

        float halfWidth = strokeStyle.LineWidth / 2f;
        float inflate = (strokeStyle.LineJoin == PdfStrokeJoin.Miter) ? halfWidth * Math.Max(strokeStyle.MiterLimit, 1f) : halfWidth;

        if (strokeStyle.LineCap == PdfStrokeCap.Square)
        {
            inflate = Math.Max(inflate, halfWidth * SquareCapReach);
        }

        return bounds.Inflate(inflate);
    }

    /// <summary>
    /// Returns <paramref name="path"/> grown by <paramref name="amount"/> on every side, an open subpath becoming the
    /// area within <paramref name="amount"/> of it.
    /// </summary>
    public static PdfPath Inflate(this PdfPath path, float amount)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        return PdfStrokeOutlineBuilder.BuildInflated(path, amount);
    }

    /// <summary>
    /// Returns <paramref name="path"/>, as filled, thickened by moving every point outward by
    /// <paramref name="strengthX"/> horizontally and <paramref name="strengthY"/> vertically on each side. Unlike
    /// <see cref="Inflate"/>, corners stay sharp and the path keeps its segments.
    /// </summary>
    public static PdfPath Embolden(this PdfPath path, float strengthX, float strengthY)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        return PdfPathEmbolden.Build(path, strengthX, strengthY);
    }

    /// <summary>
    /// Whether <paramref name="point"/> lies inside <paramref name="path"/> filled with its <see cref="PdfPath.FillType"/>,
    /// an open subpath closed for filling as usual.
    /// </summary>
    public static bool Contains(this PdfPath path, in PdfPoint point)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        int winding = 0;

        if (path.GetBounds().Contains(point))
        {
            winding = PdfPathWinding.GetWinding(path, PdfPoint.AsVector2(point));
        }

        if (path.FillType == PdfPathFillType.EvenOdd)
        {
            return (winding & 1) != 0;
        }
        else
        {
            return winding != 0;
        }
    }

    /// <summary>
    /// Adds a closed rectangular contour.
    /// </summary>
    public static void AddRect(this PdfPathBuilder path, in PdfRectangle rect)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        path.MoveTo(rect.Left, rect.Top);
        path.LineTo(rect.Right, rect.Top);
        path.LineTo(rect.Right, rect.Bottom);
        path.LineTo(rect.Left, rect.Bottom);
        path.Close();
    }

    /// <summary>
    /// Adds a closed contour for each of <paramref name="quadrilaterals"/>, four points each in drawing order.
    /// </summary>
    public static void AddQuadrilaterals(this PdfPathBuilder path, PdfPoint[][] quadrilaterals)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (quadrilaterals == null)
        {
            throw new ArgumentNullException(nameof(quadrilaterals));
        }

        foreach (PdfPoint[] quadrilateral in quadrilaterals)
        {
            path.MoveTo(quadrilateral[0]);
            path.LineTo(quadrilateral[1]);
            path.LineTo(quadrilateral[2]);
            path.LineTo(quadrilateral[3]);
            path.Close();
        }
    }

    /// <summary>
    /// Adds a closed elliptical contour inscribed within <paramref name="rect"/>.
    /// </summary>
    public static void AddOval(this PdfPathBuilder path, in PdfRectangle rect)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        float centerX = rect.MidX;
        float centerY = rect.MidY;
        float radiusX = rect.Width / 2f;
        float radiusY = rect.Height / 2f;
        float offsetX = radiusX * OvalKappa;
        float offsetY = radiusY * OvalKappa;

        PdfPoint right = new(centerX + radiusX, centerY);
        PdfPoint bottom = new(centerX, centerY + radiusY);
        PdfPoint left = new(centerX - radiusX, centerY);
        PdfPoint top = new(centerX, centerY - radiusY);

        path.MoveTo(right);
        path.CubicTo(new PdfPoint(centerX + radiusX, centerY + offsetY), new PdfPoint(centerX + offsetX, centerY + radiusY), bottom);
        path.CubicTo(new PdfPoint(centerX - offsetX, centerY + radiusY), new PdfPoint(centerX - radiusX, centerY + offsetY), left);
        path.CubicTo(new PdfPoint(centerX - radiusX, centerY - offsetY), new PdfPoint(centerX - offsetX, centerY - radiusY), top);
        path.CubicTo(new PdfPoint(centerX + offsetX, centerY - radiusY), new PdfPoint(centerX + radiusX, centerY - offsetY), right);
        path.Close();
    }

    /// <summary>
    /// Adds a closed circular contour centered at <paramref name="center"/>.
    /// </summary>
    public static void AddCircle(this PdfPathBuilder path, in PdfPoint center, float radius)
        => path.AddOval(new PdfRectangle(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius));

    /// <summary>
    /// Adds a closed rectangular contour with rounded corners of radius <paramref name="cornerRadiusX"/>
    /// by <paramref name="cornerRadiusY"/>.
    /// </summary>
    public static void AddRoundRect(this PdfPathBuilder path, in PdfRectangle rect, float cornerRadiusX, float cornerRadiusY)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        float radiusX = Math.Min(cornerRadiusX, rect.Width / 2f);
        float radiusY = Math.Min(cornerRadiusY, rect.Height / 2f);
        float offsetX = radiusX * OvalKappa;
        float offsetY = radiusY * OvalKappa;

        float left = rect.Left;
        float top = rect.Top;
        float right = rect.Right;
        float bottom = rect.Bottom;

        path.MoveTo(left + radiusX, top);
        path.LineTo(right - radiusX, top);
        path.CubicTo(new PdfPoint(right - radiusX + offsetX, top), new PdfPoint(right, top + radiusY - offsetY), new PdfPoint(right, top + radiusY));
        path.LineTo(right, bottom - radiusY);
        path.CubicTo(new PdfPoint(right, bottom - radiusY + offsetY), new PdfPoint(right - radiusX + offsetX, bottom), new PdfPoint(right - radiusX, bottom));
        path.LineTo(left + radiusX, bottom);
        path.CubicTo(new PdfPoint(left + radiusX - offsetX, bottom), new PdfPoint(left, bottom - radiusY + offsetY), new PdfPoint(left, bottom - radiusY));
        path.LineTo(left, top + radiusY);
        path.CubicTo(new PdfPoint(left, top + radiusY - offsetY), new PdfPoint(left + radiusX - offsetX, top), new PdfPoint(left + radiusX, top));
        path.Close();
    }

    /// <summary>
    /// Adds an elliptical arc as a new (unclosed) subpath, inscribed within <paramref name="oval"/>.
    /// Angles are degrees measured from the positive x-axis, with positive values sweeping clockwise.
    /// </summary>
    public static void AddArc(this PdfPathBuilder path, in PdfRectangle oval, float startAngleDegrees, float sweepAngleDegrees)
    {
        if (path == null)
        {
            throw new ArgumentNullException(nameof(path));
        }

        if (sweepAngleDegrees == 0)
        {
            return;
        }

        Vector2 center = new(oval.MidX, oval.MidY);
        Vector2 radius = new(oval.Width / 2f, oval.Height / 2f);
        float startRadians = startAngleDegrees * MathF.PI / 180f;

        path.MoveTo(PdfPoint.AsPdfPoint(center + (radius * new Vector2(MathF.Cos(startRadians), MathF.Sin(startRadians)))));
        path.ArcTo(center, radius.X, radius.Y, startAngleDegrees, sweepAngleDegrees);
    }

    /// <summary>
    /// Adds an elliptical arc around <paramref name="center"/> as cubic segments, continuing from the current point,
    /// which is the point at <paramref name="startAngleDegrees"/>. Angles follow <see cref="AddArc"/>.
    /// </summary>
    internal static void ArcTo(this PdfPathBuilder path, Vector2 center, float radiusX, float radiusY, float startAngleDegrees, float sweepAngleDegrees)
    {
        var pieceCount = (int)MathF.Ceiling(MathF.Abs(sweepAngleDegrees) / 90f);
        float pieceSweep = sweepAngleDegrees / pieceCount;
        Vector2 radius = new(radiusX, radiusY);

        for (int piece = 0; piece < pieceCount; piece++)
        {
            AddArcPiece(path, center, radius, startAngleDegrees + (pieceSweep * piece), pieceSweep);
        }
    }

    /// <summary>
    /// Adds one arc piece of at most 90 degrees with the tan(sweep/4) arc-to-cubic approximation.
    /// </summary>
    private static void AddArcPiece(PdfPathBuilder path, Vector2 center, Vector2 radius, float startAngleDegrees, float sweepAngleDegrees)
    {
        float startRadians = startAngleDegrees * MathF.PI / 180f;
        float endRadians = (startAngleDegrees + sweepAngleDegrees) * MathF.PI / 180f;
        float alpha = (4f / 3f) * MathF.Tan((endRadians - startRadians) / 4f);

        Vector2 startDirection = new(MathF.Cos(startRadians), MathF.Sin(startRadians));
        Vector2 endDirection = new(MathF.Cos(endRadians), MathF.Sin(endRadians));

        Vector2 control1 = center + (radius * (startDirection + PdfVectorMath.LeftNormal(startDirection, alpha)));
        Vector2 control2 = center + (radius * (endDirection - PdfVectorMath.LeftNormal(endDirection, alpha)));
        Vector2 end = center + (radius * endDirection);

        path.CubicTo(PdfPoint.AsPdfPoint(control1), PdfPoint.AsPdfPoint(control2), PdfPoint.AsPdfPoint(end));
    }
}
