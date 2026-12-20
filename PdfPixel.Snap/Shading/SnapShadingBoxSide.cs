using PdfPixel.Geometry;
using System;
using System.Numerics;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// One side of a shading's bounding box on the device: the two edges from its top corner through a middle corner to
/// its bottom corner, as x along y.
/// </summary>
internal readonly struct SnapShadingBoxSide
{
    private readonly float _topX;
    private readonly float _topY;
    private readonly float _middleX;
    private readonly float _middleY;
    private readonly float _upperSlope;
    private readonly float _lowerSlope;

    /// <summary>
    /// Creates the side from <paramref name="top"/> through <paramref name="middle"/> to <paramref name="bottom"/>.
    /// </summary>
    public SnapShadingBoxSide(in PdfPoint top, in PdfPoint middle, in PdfPoint bottom)
    {
        _topX = top.X;
        _topY = top.Y;
        _middleX = middle.X;
        _middleY = middle.Y;
        _upperSlope = GetSlope(top, middle);
        _lowerSlope = GetSlope(middle, bottom);
    }

    /// <summary>
    /// Returns the smallest (X) and largest (Y) x the side takes between <paramref name="bandTop"/> and
    /// <paramref name="bandBottom"/>, both between its top and bottom corners.
    /// </summary>
    public Vector2 GetXRange(float bandTop, float bandBottom)
    {
        float topX = GetX(bandTop);
        float bottomX = GetX(bandBottom);
        float minimumX = MathF.Min(topX, bottomX);
        float maximumX = MathF.Max(topX, bottomX);

        if (_middleY > bandTop && _middleY < bandBottom)
        {
            minimumX = MathF.Min(minimumX, _middleX);
            maximumX = MathF.Max(maximumX, _middleX);
        }

        return new Vector2(minimumX, maximumX);
    }

    /// <summary>
    /// Returns the x of the side at <paramref name="y"/>, between the top and bottom corners.
    /// </summary>
    private float GetX(float y)
    {
        if (y < _middleY)
        {
            return _topX + ((y - _topY) * _upperSlope);
        }
        else
        {
            return _middleX + ((y - _middleY) * _lowerSlope);
        }
    }

    /// <summary>
    /// Returns the change of x per unit of y from <paramref name="upper"/> to <paramref name="lower"/>, 0 for a
    /// horizontal edge.
    /// </summary>
    private static float GetSlope(in PdfPoint upper, in PdfPoint lower)
    {
        float height = lower.Y - upper.Y;

        if (height > 0)
        {
            return (lower.X - upper.X) / height;
        }

        return 0;
    }
}
