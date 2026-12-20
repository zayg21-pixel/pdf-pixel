using PdfPixel.Geometry;
using System;
using System.Numerics;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The pixels a shading's bounding box (ISO 32000-2, Table 77) touches on the device, row by row; a box of no size
/// touches the pixel it lies in.
/// </summary>
internal readonly struct SnapShadingBox
{
    private readonly SnapShadingBoxSide _firstSide;
    private readonly SnapShadingBoxSide _secondSide;
    private readonly float _minimumY;
    private readonly float _maximumY;

    /// <summary>
    /// Initializes the box <paramref name="boundingBox"/>, in shading space, placed on the device by
    /// <paramref name="shadingToDevice"/>.
    /// </summary>
    public SnapShadingBox(in PdfRectangle boundingBox, in PdfMatrix shadingToDevice)
    {
        PdfQuadrilateral corners = shadingToDevice.MapQuadrilateral(boundingBox);
        PdfRectangle bounds = corners.Bounds;
        PdfQuadrilateral fromTop = corners;

        if (corners.Second.Y == bounds.Top)
        {
            fromTop = new PdfQuadrilateral(corners.Second, corners.Third, corners.Fourth, corners.First);
        }
        else if (corners.Third.Y == bounds.Top)
        {
            fromTop = new PdfQuadrilateral(corners.Third, corners.Fourth, corners.First, corners.Second);
        }
        else if (corners.Fourth.Y == bounds.Top)
        {
            fromTop = new PdfQuadrilateral(corners.Fourth, corners.First, corners.Second, corners.Third);
        }

        var left = (int)MathF.Floor(bounds.Left);
        var top = (int)MathF.Floor(bounds.Top);

        _firstSide = new SnapShadingBoxSide(fromTop.First, fromTop.Second, fromTop.Third);
        _secondSide = new SnapShadingBoxSide(fromTop.First, fromTop.Fourth, fromTop.Third);
        _minimumY = bounds.Top;
        _maximumY = bounds.Bottom;
        Pixels = new PdfIntegerRectangle(left, top, Math.Max(left + 1, (int)MathF.Ceiling(bounds.Right)), Math.Max(top + 1, (int)MathF.Ceiling(bounds.Bottom)));
    }

    /// <summary>
    /// Gets the pixels the box touches.
    /// </summary>
    public PdfIntegerRectangle Pixels { get; }

    /// <summary>
    /// Returns the columns the box touches in row <paramref name="y"/>, none when it does not reach the row.
    /// </summary>
    public SnapColumnSpan GetColumns(int y)
    {
        if (y < Pixels.Top || y >= Pixels.Bottom)
        {
            return default;
        }

        if (_maximumY == _minimumY)
        {
            return new SnapColumnSpan(Pixels.Left, Pixels.Right);
        }

        float bandTop = MathF.Max(y, _minimumY);
        float bandBottom = MathF.Min(y + 1, _maximumY);
        Vector2 firstRange = _firstSide.GetXRange(bandTop, bandBottom);
        Vector2 secondRange = _secondSide.GetXRange(bandTop, bandBottom);
        var left = (int)MathF.Floor(MathF.Min(firstRange.X, secondRange.X));

        return new SnapColumnSpan(left, Math.Max(left + 1, (int)MathF.Ceiling(MathF.Max(firstRange.Y, secondRange.Y))));
    }
}
