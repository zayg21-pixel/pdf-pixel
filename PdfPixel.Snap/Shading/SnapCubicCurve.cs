using PdfPixel.Geometry;
using System.Numerics;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// A cubic Bézier curve on the device.
/// </summary>
internal readonly struct SnapCubicCurve
{
    private readonly Vector4 _x;
    private readonly Vector4 _y;

    /// <summary>
    /// Creates the curve of four control points.
    /// </summary>
    /// <param name="x">The x coordinates of the four control points.</param>
    /// <param name="y">The y coordinates of the four control points.</param>
    public SnapCubicCurve(Vector4 x, Vector4 y)
    {
        _x = x;
        _y = y;
    }

    /// <summary>
    /// Returns the cubic Bernstein weights at <paramref name="t"/>.
    /// </summary>
    public static Vector4 GetWeights(float t)
    {
        float inverse = 1 - t;
        float inverseSquared = inverse * inverse;
        float squared = t * t;

        return new Vector4(inverseSquared * inverse, 3 * t * inverseSquared, 3 * squared * inverse, squared * t);
    }

    /// <summary>
    /// Returns the point of the curve whose Bernstein weights are <paramref name="weights"/>.
    /// </summary>
    public PdfPoint Evaluate(Vector4 weights) => new(Vector4.Dot(_x, weights), Vector4.Dot(_y, weights));
}
