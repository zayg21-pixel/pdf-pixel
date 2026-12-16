using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Geometry.PathOperations;

/// <summary>
/// Vector helpers shared by the path operations.
/// </summary>
public static class PdfVectorMath
{
    /// <summary>
    /// The distance below which two points are the same and a vector has no direction.
    /// </summary>
    public const float Epsilon = 1e-4f;

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> lie within <see cref="Epsilon"/> of each other.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool PointsEqual(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) <= (Epsilon * Epsilon);

    /// <summary>
    /// The unit vector from <paramref name="from"/> toward <paramref name="to"/>, or zero when they are the same point.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 Direction(Vector2 from, Vector2 to) => NormalizeOrZero(to - from);

    /// <summary>
    /// The unit vector along <paramref name="delta"/>, or zero when it is shorter than
    /// <see cref="Epsilon"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 NormalizeOrZero(Vector2 delta)
        => (delta.LengthSquared() <= (Epsilon * Epsilon)) ? Vector2.Zero : Vector2.Normalize(delta);

    /// <summary>
    /// <paramref name="direction"/> turned a quarter turn counterclockwise and scaled by <paramref name="scale"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 LeftNormal(Vector2 direction, float scale) => new Vector2(-direction.Y, direction.X) * scale;

    /// <summary>
    /// <paramref name="point"/> moved <paramref name="halfWidth"/> to the left of <paramref name="direction"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 Offset(Vector2 point, Vector2 direction, float halfWidth) => point + LeftNormal(direction, halfWidth);

    /// <summary>
    /// The two-dimensional cross product: positive when <paramref name="b"/> turns counterclockwise from <paramref name="a"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Cross(Vector2 a, Vector2 b) => Vector2.Dot(LeftNormal(a, 1f), b);

    /// <summary>
    /// The point where the line through <paramref name="firstPoint"/> along <paramref name="firstDirection"/> meets the
    /// line through <paramref name="secondPoint"/> along <paramref name="secondDirection"/>.
    /// </summary>
    public static Vector2 IntersectLines(Vector2 firstPoint, Vector2 firstDirection, Vector2 secondPoint, Vector2 secondDirection)
    {
        float distance = Cross(secondPoint - firstPoint, secondDirection) / Cross(firstDirection, secondDirection);

        return firstPoint + (firstDirection * distance);
    }

    /// <summary>
    /// The angle of <paramref name="direction"/> from the x axis, in degrees.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float AngleDegreesOf(Vector2 direction) => MathF.Atan2(direction.Y, direction.X) * 180f / MathF.PI;

    /// <summary>
    /// The signed angle from <paramref name="a"/> to <paramref name="b"/>, in degrees: positive counterclockwise.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float AngleDegrees(Vector2 a, Vector2 b)
    {
        float cross = Vector2.Dot(LeftNormal(a, 1f), b);
        float dot = Vector2.Dot(a, b);
        return MathF.Atan2(cross, dot) * 180f / MathF.PI;
    }

    /// <summary>
    /// Twice the signed area of the polygon through the segment ends and the cubic control points: positive for a
    /// counterclockwise contour.
    /// </summary>
    internal static float GetSignedArea(List<IPdfContourSegment> segments)
    {
        float area = 0f;

        foreach (IPdfContourSegment segment in segments)
        {
            if (segment is PdfCubicContourSegment cubic)
            {
                area += Cross(cubic.Start, cubic.Control1)
                    + Cross(cubic.Control1, cubic.Control2)
                    + Cross(cubic.Control2, cubic.End);
            }
            else
            {
                area += Cross(segment.Start, segment.End);
            }
        }

        return area;
    }

    /// <summary>
    /// Unit tangent at the midpoint (<c>t = 0.5</c>) of the cubic Bézier defined by these control points, taken
    /// from the final de Casteljau chord. Zero for a fully degenerate curve.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 CubicMidpointTangent(Vector2 start, Vector2 control1, Vector2 control2, Vector2 end)
        => NormalizeOrZero((control2 + end - start - control1) * 0.25f);

    /// <summary>
    /// Finds the point where the line through <paramref name="p1"/> along <paramref name="d1"/> meets the line through
    /// <paramref name="p2"/> along <paramref name="d2"/>. Returns false when the lines are parallel.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryIntersectLines(Vector2 p1, Vector2 d1, Vector2 p2, Vector2 d2, out Vector2 intersection)
    {
        float denominator = Vector2.Dot(LeftNormal(d1, 1f), d2);
        if (MathF.Abs(denominator) <= Epsilon)
        {
            intersection = default;
            return false;
        }

        Vector2 delta = p2 - p1;
        float t = Vector2.Dot(LeftNormal(delta, 1f), d2) / denominator;

        intersection = p1 + (d1 * t);
        return true;
    }

    /// <summary>
    /// The point where the circles of <paramref name="radius"/> around <paramref name="firstCenter"/> and
    /// <paramref name="secondCenter"/> meet on the left of the line from the first center to the second, or on
    /// its right when <paramref name="leftSide"/> is false. The midpoint of the centers when the circles do not meet.
    /// </summary>
    public static Vector2 GetCircleIntersection(Vector2 firstCenter, Vector2 secondCenter, float radius, bool leftSide)
    {
        Vector2 delta = secondCenter - firstCenter;
        float height = MathF.Sqrt(MathF.Max(0f, (radius * radius) - (delta.LengthSquared() / 4f)));
        Vector2 sideOffset = LeftNormal(NormalizeOrZero(delta), leftSide ? height : -height);

        return ((firstCenter + secondCenter) * 0.5f) + sideOffset;
    }
}
