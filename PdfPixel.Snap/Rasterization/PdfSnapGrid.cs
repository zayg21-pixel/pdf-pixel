using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Rasterization;

/// <summary>
/// How shapes and images meet the device pixel grid (ISO 32000-2 10.7.4): an axis-aligned image or rectangle paints the
/// pixels whose centers it holds (at least one per axis), and anything else is antialiased.
/// </summary>
public static partial class PdfSnapGrid
{
    /// <summary>
    /// The largest distance, in device pixels, a flattened curve, a stroke's offset curve or a subdivided shading patch
    /// may stray from the true one, in place of the flatness tolerance a content stream sets (ISO 32000-2 10.7.2).
    /// </summary>
    internal const float FlatnessTolerance = 0.1f;

    /// <summary>
    /// The largest error, as a fraction of each color component's range, of the colors a shading interpolates in place
    /// of its own (ISO 32000-2 10.7.3, the smoothness tolerance a content stream sets, which is not used).
    /// </summary>
    internal const float SmoothnessTolerance = 1f / 256;

    // Least distance in device pixels within which coordinates computed in float count as the same, so that a
    // rectangle placed exactly on a pixel boundary does not gain a pixel from rounding error.
    private const float CoordinateTolerance = 1f / 1024;

    // Error of a device coordinate computed in float, relative to the magnitude of the terms it sums: a few roundings
    // of 2^-24 each, from composing the matrix and mapping through it. Terms far larger than the coordinate, a page
    // pixel far from the origin less the offset of the tile holding it, raise the tolerance above the least one.
    private const float RelativeMappingError = 4f / (1 << 24);

    // Bound on pixel coordinates, far outside any surface, so that huge or infinite geometry stays an int.
    private const double CoordinateLimit = 1 << 24;

    /// <summary>
    /// Maps <paramref name="bounds"/> through <paramref name="deviceMatrix"/>, puts every edge on the whole device pixel
    /// nearest to it, and maps the result back.
    /// </summary>
    public static PdfRectangle SnapToWholeDevicePixels(in PdfRectangle bounds, in PdfMatrix deviceMatrix)
    {
        PdfRectangle deviceRect = SnapToDevicePixels(deviceMatrix.MapRect(bounds));

        return deviceMatrix.Invert().MapRect(deviceRect);
    }

    /// <summary>
    /// Puts every edge of <paramref name="deviceRect"/> on the whole device pixel nearest to it, and gives an axis whose
    /// edges rounded onto the same boundary a whole pixel of its own, so that a mark too thin to round to anything still
    /// covers a row. The rescued axis keeps the edge it rounded to and grows away from it, so the edge geometry abutting
    /// this one shares stays shared.
    /// </summary>
    internal static PdfRectangle SnapToDevicePixels(in PdfRectangle deviceRect)
    {
        float left = SnapToWholePixel(deviceRect.Left);
        float top = SnapToWholePixel(deviceRect.Top);

        return new PdfRectangle(
            left,
            top,
            MathF.Max(SnapToWholePixel(deviceRect.Right), left + 1f),
            MathF.Max(SnapToWholePixel(deviceRect.Bottom), top + 1f));
    }

    /// <summary>
    /// Rounds one device coordinate to the whole pixel nearest to it, taking a coordinate exactly halfway to the higher
    /// one. Each coordinate is rounded on its own, so every command sends a given coordinate to the same pixel whatever
    /// geometry it belongs to, and two rectangles sharing an edge come out still sharing it rather than with a gap or an
    /// overlap between them. Rounding a halfway coordinate the same way wherever it sits is what keeps a rectangle a
    /// whole number of pixels wide from changing width as it moves across the grid.
    /// </summary>
    public static float SnapToWholePixel(float deviceCoordinate) => MathF.Floor(deviceCoordinate + 0.5f);

    /// <summary>
    /// Returns the pixels a filled <paramref name="path"/> paints when it is an axis-aligned rectangle, otherwise
    /// <see langword="null"/>.
    /// </summary>
    internal static PdfIntegerRectangle? GetShapePixels(PdfPath path, in PdfMatrix deviceMatrix)
    {
        if (path.IsRectangle)
        {
            return GetRectanglePixels(path.GetBounds(), deviceMatrix);
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the pixels whose centers a filled <paramref name="rectangle"/> holds, at least one per axis, or
    /// <see langword="null"/> when the transformation turns or skews it.
    /// </summary>
    internal static PdfIntegerRectangle? GetRectanglePixels(in PdfRectangle rectangle, in PdfMatrix deviceMatrix)
    {
        PdfSize tolerance = GetTolerance(GetTermMagnitudes(rectangle, deviceMatrix));
        PdfRectangle? deviceRectangle = MapAxisAligned(rectangle, deviceMatrix, tolerance);

        if (deviceRectangle != null)
        {
            return GetCenteredPixels(deviceRectangle.Value, tolerance);
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the smallest whole-pixel rectangle holding <paramref name="rectangle"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfIntegerRectangle RoundOut(in PdfRectangle rectangle)
    {
        return new(
            ToIndex(Math.Floor(rectangle.Left)),
            ToIndex(Math.Floor(rectangle.Top)),
            ToIndex(Math.Ceiling(rectangle.Right)),
            ToIndex(Math.Ceiling(rectangle.Bottom)));
    }

    /// <summary>
    /// Returns the pixels <paramref name="rectangle"/> touches, a point on a pixel's lower boundary touching it
    /// (ISO 32000-2 10.7.4).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfIntegerRectangle GetTouchedPixels(in PdfRectangle rectangle)
    {
        return new(
            ToIndex(Math.Floor(rectangle.Left)),
            ToIndex(Math.Floor(rectangle.Top)),
            ToIndex(Math.Floor(rectangle.Right) + 1),
            ToIndex(Math.Floor(rectangle.Bottom) + 1));
    }

    /// <summary>
    /// Returns, per device axis, the largest magnitude of the terms <paramref name="deviceMatrix"/> sums when it maps a
    /// point of <paramref name="rectangle"/>: the farthest corner mapped through the magnitudes of the matrix's entries.
    /// </summary>
    private static PdfSize GetTermMagnitudes(in PdfRectangle rectangle, in PdfMatrix deviceMatrix)
    {
        PdfMatrix magnitudes = new(
            Math.Abs(deviceMatrix.ScaleX),
            Math.Abs(deviceMatrix.SkewX),
            Math.Abs(deviceMatrix.TranslateX),
            Math.Abs(deviceMatrix.SkewY),
            Math.Abs(deviceMatrix.ScaleY),
            Math.Abs(deviceMatrix.TranslateY));
        PdfPoint farthestCorner = new(
            Math.Max(Math.Abs(rectangle.Left), Math.Abs(rectangle.Right)),
            Math.Max(Math.Abs(rectangle.Top), Math.Abs(rectangle.Bottom)));

        PdfPoint mappedCorner = magnitudes.MapPoint(farthestCorner);

        return new PdfSize(mappedCorner.X, mappedCorner.Y);
    }

    /// <summary>
    /// Returns, per device axis, the tolerance of device coordinates computed in float from terms of
    /// <paramref name="termMagnitudes"/> together.
    /// </summary>
    private static PdfSize GetTolerance(in PdfSize termMagnitudes)
        => new(GetTolerance(termMagnitudes.Width), GetTolerance(termMagnitudes.Height));

    /// <summary>
    /// Returns the tolerance of a device coordinate computed in float from terms of <paramref name="termMagnitude"/>
    /// together, never below the least coordinate tolerance.
    /// </summary>
    private static float GetTolerance(float termMagnitude) => Math.Max(CoordinateTolerance, termMagnitude * RelativeMappingError);

    private static PdfRectangle? MapAxisAligned(in PdfRectangle rectangle, in PdfMatrix deviceMatrix, in PdfSize tolerance)
    {
        PdfQuadrilateral corners = deviceMatrix.MapQuadrilateral(rectangle);
        PdfRectangle bounds = corners.Bounds;
        bool isAxisAligned = IsBoundsCorner(corners.First, bounds, tolerance)
            && IsBoundsCorner(corners.Second, bounds, tolerance)
            && IsBoundsCorner(corners.Third, bounds, tolerance)
            && IsBoundsCorner(corners.Fourth, bounds, tolerance);

        if (isAxisAligned)
        {
            return bounds;
        }
        else
        {
            return null;
        }
    }

    // ISO 32000-2 10.7.4 paints only the pixels whose centers lie in an image's footprint, so an image thinner than a
    // pixel can paint nothing. Writers draw rules and table borders as a 1x1 image stretched to a hairline, which
    // other viewers show at every zoom; by the spec they would come and go as the zoom changes. An image therefore
    // paints at least one pixel per axis: the one holding its middle.
    private static PdfIntegerRectangle GetCenteredPixels(in PdfRectangle bounds, in PdfSize tolerance)
    {
        int left = ToIndex(Math.Ceiling(bounds.Left - 0.5 - tolerance.Width));
        int top = ToIndex(Math.Ceiling(bounds.Top - 0.5 - tolerance.Height));
        int right = ToIndex(Math.Ceiling(bounds.Right - 0.5 - tolerance.Width));
        int bottom = ToIndex(Math.Ceiling(bounds.Bottom - 0.5 - tolerance.Height));

        if (right <= left)
        {
            left = ToIndex(Math.Floor((bounds.Left + bounds.Right) * 0.5));
            right = left + 1;
        }

        if (bottom <= top)
        {
            top = ToIndex(Math.Floor((bounds.Top + bounds.Bottom) * 0.5));
            bottom = top + 1;
        }

        return new PdfIntegerRectangle(left, top, right, bottom);
    }

    private static bool IsBoundsCorner(in PdfPoint point, in PdfRectangle bounds, in PdfSize tolerance)
    {
        bool onVerticalSide = Math.Abs(point.X - bounds.Left) <= tolerance.Width
            || Math.Abs(point.X - bounds.Right) <= tolerance.Width;
        bool onHorizontalSide = Math.Abs(point.Y - bounds.Top) <= tolerance.Height
            || Math.Abs(point.Y - bounds.Bottom) <= tolerance.Height;

        return onVerticalSide && onHorizontalSide;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ToIndex(double value) => (int)Math.Max(-CoordinateLimit, Math.Min(CoordinateLimit, value));
}
