using PdfPixel.Annotations.Icons;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using System;
using System.Windows;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// Converts the annotation icons of the core library into WPF drawings.
/// </summary>
internal static class WpfAnnotationIconConverter
{
    /// <summary>
    /// Returns the frozen drawing of <paramref name="icon"/> fitted into the unit square with the y axis down, centered
    /// on its shorter side, its exterior paths in <paramref name="exteriorColor"/> and its interior paths in
    /// <paramref name="interiorColor"/>.
    /// </summary>
    public static DrawingGroup CreateDrawing(PdfAnnotationIconDefinition icon, System.Windows.Media.Color exteriorColor, System.Windows.Media.Color interiorColor)
    {
        float scale = Math.Min(1f / icon.Width, 1f / icon.Height);
        float offsetX = (1f - (icon.Width * scale)) / 2f;
        float offsetY = (1f - (icon.Height * scale)) / 2f;

        PdfMatrix iconToUnit = icon.ViewportMatrix
            .PostConcat(PdfMatrix.CreateScaleTranslation(1, -1, 0, icon.Height))
            .PostConcat(PdfMatrix.CreateScaleTranslation(scale, scale, offsetX, offsetY));

        MatrixTransform transform = new(new Matrix(iconToUnit.ScaleX, iconToUnit.SkewY, iconToUnit.SkewX, iconToUnit.ScaleY, iconToUnit.TranslateX, iconToUnit.TranslateY));
        transform.Freeze();

        DrawingGroup drawing = new()
        {
            Transform = transform,
            Opacity = icon.Opacity
        };

        using (DrawingContext drawingContext = drawing.Open())
        {
            foreach (PdfAnnotationIconPath iconPath in icon.Paths)
            {
                SolidColorBrush? fillBrush = CreateBrush(iconPath.FillColorType, iconPath.FillPaint, iconPath.FillOpacity, exteriorColor, interiorColor);
                SolidColorBrush? strokeBrush = CreateBrush(iconPath.StrokeColorType, iconPath.StrokePaint, iconPath.StrokeOpacity, exteriorColor, interiorColor);

                drawingContext.DrawGeometry(fillBrush, CreatePen(strokeBrush, iconPath), CreateGeometry(iconPath.Path));
            }
        }

        drawing.Freeze();

        return drawing;
    }

    /// <summary>
    /// Returns the frozen geometry of <paramref name="path"/>, each subpath a figure, closed when the path closes it; a
    /// line or curve after a close starts a new figure where the closed one started.
    /// </summary>
    private static PathGeometry CreateGeometry(PdfPath path)
    {
        PathGeometry geometry = new() { FillRule = (path.FillType == PdfPathFillType.EvenOdd) ? FillRule.EvenOdd : FillRule.Nonzero };
        PathFigure? figure = null;
        Point figureStart = default;

        foreach (PdfPathSegment segment in path.Segments)
        {
            ReadOnlySpan<PdfPoint> points = segment.Points;

            if (segment.Type == PdfPathSegmentType.MoveTo)
            {
                figureStart = ToPoint(points[0]);
                figure = StartFigure(geometry, figureStart);
            }
            else if (segment.Type == PdfPathSegmentType.Close)
            {
                if (figure != null)
                {
                    figure.IsClosed = true;
                }

                figure = null;
            }
            else
            {
                if (figure == null)
                {
                    figure = StartFigure(geometry, figureStart);
                }

                figure.Segments.Add(CreateSegment(segment.Type, points));
            }
        }

        geometry.Freeze();

        return geometry;
    }

    private static PathFigure StartFigure(PathGeometry geometry, Point start)
    {
        PathFigure figure = new() { StartPoint = start };
        geometry.Figures.Add(figure);

        return figure;
    }

    /// <summary>
    /// Returns the segment of a line or a cubic curve of <paramref name="segmentType"/> through <paramref name="points"/>.
    /// </summary>
    private static PathSegment CreateSegment(PdfPathSegmentType segmentType, in ReadOnlySpan<PdfPoint> points)
    {
        if (segmentType == PdfPathSegmentType.CubicTo)
        {
            return new BezierSegment(ToPoint(points[0]), ToPoint(points[1]), ToPoint(points[2]), isStroked: true);
        }
        else
        {
            return new LineSegment(ToPoint(points[0]), isStroked: true);
        }
    }

    /// <summary>
    /// Returns the frozen brush of a path's fill or stroke of <paramref name="colorType"/>: the exterior or interior
    /// color, or the color of <paramref name="overridePaint"/>, at <paramref name="opacity"/>; <see langword="null"/>
    /// when the path has none.
    /// </summary>
    private static SolidColorBrush? CreateBrush(
        PdfAnnotationIconColorType colorType,
        PdfPaint? overridePaint,
        float opacity,
        System.Windows.Media.Color exteriorColor,
        System.Windows.Media.Color interiorColor)
    {
        System.Windows.Media.Color? color = colorType switch
        {
            PdfAnnotationIconColorType.Interior => interiorColor,
            PdfAnnotationIconColorType.Exterior => exteriorColor,
            PdfAnnotationIconColorType.Override when overridePaint != null => ToColor(overridePaint),
            _ => null
        };

        if (color == null)
        {
            return null;
        }

        SolidColorBrush brush = new(color.Value) { Opacity = opacity };
        brush.Freeze();

        return brush;
    }

    /// <summary>
    /// Returns the frozen pen stroking <paramref name="iconPath"/> with <paramref name="brush"/>, or
    /// <see langword="null"/> when there is no brush.
    /// </summary>
    private static Pen? CreatePen(SolidColorBrush? brush, PdfAnnotationIconPath iconPath)
    {
        if (brush == null)
        {
            return null;
        }

        PenLineCap lineCap = ToLineCap(iconPath.StrokeCap);

        Pen pen = new(brush, iconPath.StrokeWidth)
        {
            StartLineCap = lineCap,
            EndLineCap = lineCap,
            LineJoin = ToLineJoin(iconPath.StrokeJoin)
        };
        pen.Freeze();

        return pen;
    }

    /// <summary>
    /// Returns the color of <paramref name="paint"/>, a DeviceRGB color as the icon resources define them.
    /// </summary>
    private static System.Windows.Media.Color ToColor(PdfPaint paint)
    {
        ReadOnlySpan<float> components = paint.Color.Components.Span;

        return System.Windows.Media.Color.FromArgb(ToColorByte(paint.Alpha), ToColorByte(components[0]), ToColorByte(components[1]), ToColorByte(components[2]));
    }

    private static byte ToColorByte(float component) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, component)) * 255f);

    private static Point ToPoint(in PdfPoint point) => new(point.X, point.Y);

    private static PenLineCap ToLineCap(PdfStrokeCap cap)
    {
        return cap switch
        {
            PdfStrokeCap.Round => PenLineCap.Round,
            PdfStrokeCap.Square => PenLineCap.Square,
            _ => PenLineCap.Flat
        };
    }

    private static PenLineJoin ToLineJoin(PdfStrokeJoin join)
    {
        return join switch
        {
            PdfStrokeJoin.Round => PenLineJoin.Round,
            PdfStrokeJoin.Bevel => PenLineJoin.Bevel,
            _ => PenLineJoin.Miter
        };
    }
}
