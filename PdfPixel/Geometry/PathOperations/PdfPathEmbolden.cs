using System;
using System.Collections.Generic;
using System.Numerics;

namespace PdfPixel.Geometry.PathOperations;

/// <summary>
/// Thickens a filled path by moving its points outward, keeping every segment and point.
/// </summary>
internal static class PdfPathEmbolden
{
    // Corners turning more than about 160 degrees are not moved.
    private const float SharpestCorner = -0.9375f;

    /// <summary>
    /// Returns <paramref name="path"/> with every point moved outward along the bisector of its neighboring segments,
    /// by <paramref name="strengthX"/> and <paramref name="strengthY"/> on each side, or <paramref name="path"/> itself
    /// when it encloses no area.
    /// </summary>
    public static PdfPath Build(PdfPath path, float strengthX, float strengthY)
    {
        List<PdfContourMeasure> contours = PdfPathMeasure.GetContours(path);
        float signedArea = 0f;

        foreach (PdfContourMeasure contour in contours)
        {
            signedArea += PdfVectorMath.GetSignedArea(contour.Segments);
        }

        if (signedArea == 0f)
        {
            return path;
        }

        PdfPathBuilder result = new();
        List<Vector2> points = [];

        foreach (PdfContourMeasure contour in contours)
        {
            if (contour.Segments.Count > 0)
            {
                CollectPoints(contour.Segments, points);
                EmboldenContour(points, strengthX, strengthY, counterClockwise: signedArea > 0f);
                AddContour(result, contour, points);
            }
        }

        return result.Detach(path.FillType);
    }

    /// <summary>
    /// Fills <paramref name="points"/> with the start of <paramref name="segments"/>, then every control point and end
    /// in order.
    /// </summary>
    private static void CollectPoints(List<IPdfContourSegment> segments, List<Vector2> points)
    {
        points.Clear();
        points.Add(segments[0].Start);

        foreach (IPdfContourSegment segment in segments)
        {
            if (segment is PdfCubicContourSegment cubic)
            {
                points.Add(cubic.Control1);
                points.Add(cubic.Control2);
            }

            points.Add(segment.End);
        }
    }

    /// <summary>
    /// Adds <paramref name="contour"/> to <paramref name="result"/> with its points replaced by
    /// <paramref name="points"/>, in the order <see cref="CollectPoints"/> lists them.
    /// </summary>
    private static void AddContour(PdfPathBuilder result, PdfContourMeasure contour, List<Vector2> points)
    {
        result.MoveTo(PdfPoint.AsPdfPoint(points[0]));
        int pointIndex = 1;

        foreach (IPdfContourSegment segment in contour.Segments)
        {
            if (segment is PdfCubicContourSegment)
            {
                result.CubicTo(PdfPoint.AsPdfPoint(points[pointIndex]), PdfPoint.AsPdfPoint(points[pointIndex + 1]), PdfPoint.AsPdfPoint(points[pointIndex + 2]));
                pointIndex += 3;
            }
            else
            {
                result.LineTo(PdfPoint.AsPdfPoint(points[pointIndex]));
                pointIndex++;
            }
        }

        if (contour.IsClosed)
        {
            result.Close();
        }
    }

    /// <summary>
    /// Moves the points of one contour, walked as closed: points between which nothing turns move together, by the
    /// shift of the corner that ends them.
    /// </summary>
    private static void EmboldenContour(List<Vector2> points, float strengthX, float strengthY, bool counterClockwise)
    {
        int last = points.Count - 1;
        Vector2 incoming = Vector2.Zero;
        float incomingLength = 0;
        Vector2 anchor = Vector2.Zero;
        float anchorLength = 0;
        int moved = last;
        int anchorIndex = -1;
        int next = 0;

        while (next != moved && moved != anchorIndex)
        {
            Vector2 outgoing;
            float outgoingLength;

            if (next != anchorIndex)
            {
                outgoing = points[next] - points[moved];
                outgoingLength = outgoing.Length();

                if (outgoingLength == 0)
                {
                    next = (next < last) ? next + 1 : 0;
                    continue;
                }

                outgoing /= outgoingLength;
            }
            else
            {
                outgoing = anchor;
                outgoingLength = anchorLength;
            }

            if (incomingLength != 0)
            {
                if (anchorIndex < 0)
                {
                    anchorIndex = moved;
                    anchor = incoming;
                    anchorLength = incomingLength;
                }

                Vector2 shift = GetShift(incoming, incomingLength, outgoing, outgoingLength, strengthX, strengthY, counterClockwise);

                while (moved != next)
                {
                    points[moved] += shift;
                    moved = (moved < last) ? moved + 1 : 0;
                }
            }
            else
            {
                moved = next;
            }

            incoming = outgoing;
            incomingLength = outgoingLength;
            next = (next < last) ? next + 1 : 0;
        }
    }

    /// <summary>
    /// Returns the shift of the corner between the unit directions <paramref name="incoming"/> and
    /// <paramref name="outgoing"/>, along the outward bisector, limited where the neighboring segments are too short.
    /// </summary>
    private static Vector2 GetShift(Vector2 incoming, float incomingLength, Vector2 outgoing, float outgoingLength, float strengthX, float strengthY, bool counterClockwise)
    {
        float turn = Vector2.Dot(incoming, outgoing);

        if (turn <= SharpestCorner)
        {
            return Vector2.Zero;
        }

        turn += 1;

        float shiftX = incoming.Y + outgoing.Y;
        float shiftY = incoming.X + outgoing.X;
        float cross = (outgoing.X * incoming.Y) - (outgoing.Y * incoming.X);

        if (counterClockwise)
        {
            shiftY = -shiftY;
        }
        else
        {
            shiftX = -shiftX;
            cross = -cross;
        }

        float shortest = Math.Min(incomingLength, outgoingLength);

        if (strengthX * cross <= shortest * turn)
        {
            shiftX = shiftX * strengthX / turn;
        }
        else
        {
            shiftX = shiftX * shortest / cross;
        }

        if (strengthY * cross <= shortest * turn)
        {
            shiftY = shiftY * strengthY / turn;
        }
        else
        {
            shiftY = shiftY * shortest / cross;
        }

        return new Vector2(shiftX, shiftY);
    }
}
