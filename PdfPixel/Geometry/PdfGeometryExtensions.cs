using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;

namespace PdfPixel.Geometry;

/// <summary>
/// Reads geometry from PDF arrays and content stream operands.
/// </summary>
internal static class PdfGeometryExtensions
{
    /// <summary>
    /// Reads a <see cref="PdfMatrix"/> [a b c d e f] from a PDF array.
    /// Returns null if the array is not defined or has insufficient elements.
    /// </summary>
    /// <param name="array">The matrix array, or null.</param>
    public static PdfMatrix? GetMatrix(this PdfArray? array)
    {
        if (array == null || array.Count < 6)
        {
            return null;
        }

        float a = array.GetFloatOrDefault(0);
        float b = array.GetFloatOrDefault(1);
        float c = array.GetFloatOrDefault(2);
        float d = array.GetFloatOrDefault(3);
        float e = array.GetFloatOrDefault(4);
        float f = array.GetFloatOrDefault(5);

        return new PdfMatrix(a, c, e, b, d, f);
    }

    /// <summary>
    /// Reads a <see cref="PdfMatrix"/> [a b c d e f] from the first six content stream operands.
    /// Returns null if there are fewer than six operands or any of them is not a number.
    /// </summary>
    /// <param name="operands">The operands of the content stream operator.</param>
    public static PdfMatrix? GetMatrix(this in ReadOnlySpan<PdfContentStreamValue> operands)
    {
        if (operands.Length < 6)
        {
            return null;
        }

        float? a = operands[0].AsFloat();
        float? b = operands[1].AsFloat();
        float? c = operands[2].AsFloat();
        float? d = operands[3].AsFloat();
        float? e = operands[4].AsFloat();
        float? f = operands[5].AsFloat();

        if (a == null
            || b == null
            || c == null
            || d == null
            || e == null
            || f == null)
        {
            return null;
        }

        return new PdfMatrix(a.Value, c.Value, e.Value, b.Value, d.Value, f.Value);
    }

    /// <summary>
    /// Reads a <see cref="PdfPoint"/> from a 2-element PDF array.
    /// Returns null if the array is not defined or has insufficient elements.
    /// </summary>
    /// <param name="array">The point array, or null.</param>
    public static PdfPoint? GetPoint(this PdfArray? array)
    {
        if (array == null || array.Count < 2)
        {
            return null;
        }

        return new PdfPoint(array.GetFloatOrDefault(0), array.GetFloatOrDefault(1));
    }

    /// <summary>
    /// Reads an array of alternating x and y coordinates into points.
    /// </summary>
    /// <param name="pointArray">The coordinate array, or null.</param>
    /// <returns>The points, or an empty array if <paramref name="pointArray"/> is null. A trailing unpaired coordinate is ignored.</returns>
    public static PdfPoint[] GetPoints(this PdfArray? pointArray)
    {
        if (pointArray == null)
        {
            return Array.Empty<PdfPoint>();
        }

        float[] coordinates = pointArray.GetFloatArray();
        var points = new PdfPoint[coordinates.Length / 2];

        for (int index = 0; index < points.Length; index++)
        {
            points[index] = new PdfPoint(coordinates[index * 2], coordinates[(index * 2) + 1]);
        }

        return points;
    }

    /// <summary>
    /// Reads a <see cref="PdfRectangle"/> from a PDF bounding box array, normalized so that left is less than right
    /// and top less than bottom.
    /// Returns null if the array is not defined or has insufficient elements.
    /// </summary>
    /// <param name="array">The rectangle array, or null.</param>
    public static PdfRectangle? GetRectangle(this PdfArray? array)
    {
        if (array == null || array.Count < 4)
        {
            return null;
        }

        float x0 = array.GetFloatOrDefault(0);
        float y0 = array.GetFloatOrDefault(1);
        float x1 = array.GetFloatOrDefault(2);
        float y1 = array.GetFloatOrDefault(3);

        float left = Math.Min(x0, x1);
        float top = Math.Min(y0, y1);
        float right = Math.Max(x0, x1);
        float bottom = Math.Max(y0, y1);

        return new PdfRectangle(left, top, right, bottom);
    }
}
