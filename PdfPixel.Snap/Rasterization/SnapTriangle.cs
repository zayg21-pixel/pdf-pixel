using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// A device-space triangle prepared once for filling row by row: its edge slopes, the inverse of its doubled signed area
/// and the pixels it touches (ISO 32000-2 10.7.4).
/// </summary>
internal readonly struct SnapTriangle
{
    /// <summary>
    /// Prepares the triangle through <paramref name="point0"/>, <paramref name="point1"/> and <paramref name="point2"/>.
    /// </summary>
    public SnapTriangle(in PdfPoint point0, in PdfPoint point1, in PdfPoint point2)
    {
        Point0 = point0;
        Point1 = point1;
        Point2 = point2;
        Slope01 = GetSlope(point0, point1);
        Slope12 = GetSlope(point1, point2);
        Slope20 = GetSlope(point2, point0);

        float doubleArea = ((point1.X - point0.X) * (point2.Y - point0.Y)) - ((point2.X - point0.X) * (point1.Y - point0.Y));

        if (doubleArea != 0 && !float.IsNaN(doubleArea) && !float.IsInfinity(doubleArea))
        {
            InverseDoubleArea = 1 / doubleArea;
            TouchedPixels = PdfSnapGrid.GetTouchedPixels(new PdfRectangle(
                Math.Min(point0.X, Math.Min(point1.X, point2.X)),
                Math.Min(point0.Y, Math.Min(point1.Y, point2.Y)),
                Math.Max(point0.X, Math.Max(point1.X, point2.X)),
                Math.Max(point0.Y, Math.Max(point1.Y, point2.Y))));
        }
    }

    public PdfPoint Point0 { get; }

    public PdfPoint Point1 { get; }

    public PdfPoint Point2 { get; }

    public float Slope01 { get; }

    public float Slope12 { get; }

    public float Slope20 { get; }

    public float InverseDoubleArea { get; }

    /// <summary>
    /// Gets the pixels the triangle's bounds touch, or <see langword="null"/> when its area is zero or not finite.
    /// </summary>
    public PdfIntegerRectangle? TouchedPixels { get; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float GetSlope(in PdfPoint start, in PdfPoint end)
    {
        if (start.Y == end.Y)
        {
            return 0;
        }
        else
        {
            return (end.X - start.X) / (end.Y - start.Y);
        }
    }
}
