using PdfPixel.Geometry;
using PdfPixel.Shading;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The tensor-product surface Σ p_ij·B_i(u)·B_j(v) of a patch on the device, one matrix of control point coordinates
/// per axis, row i and column j, with the measures of its control net its subdivision is set from.
/// </summary>
internal readonly struct SnapPatchSurface
{
    private const int BezierOrder = 4;

    private readonly Matrix4x4 _x;
    private readonly Matrix4x4 _y;

    /// <summary>
    /// Creates the surface of <paramref name="controlPoints"/>, the 16 control points of a patch in shading space,
    /// placed on the device by <paramref name="shadingToDevice"/>.
    /// </summary>
    public SnapPatchSurface(in ReadOnlySpan<PdfPoint> controlPoints, in PdfMatrix shadingToDevice)
    {
        Matrix4x4 x = default;
        Matrix4x4 y = default;
        ref float xValue = ref Unsafe.As<Matrix4x4, float>(ref x);
        ref float yValue = ref Unsafe.As<Matrix4x4, float>(ref y);

        for (int point = 0; point < PdfPatchMesh.ControlPointCount; point++)
        {
            PdfPoint devicePoint = shadingToDevice.MapPoint(controlPoints[point]);
            Unsafe.Add(ref xValue, point) = devicePoint.X;
            Unsafe.Add(ref yValue, point) = devicePoint.Y;
        }

        ref Vector4 xRows = ref GetRows(ref x);
        ref Vector4 yRows = ref GetRows(ref y);
        Matrix4x4 xColumns = Matrix4x4.Transpose(x);
        Matrix4x4 yColumns = Matrix4x4.Transpose(y);
        Matrix4x4 xRowDifferences = GetRowDifferences(ref xRows);
        Matrix4x4 yRowDifferences = GetRowDifferences(ref yRows);
        Matrix4x4 xMixed = Matrix4x4.Transpose(xRowDifferences);
        Matrix4x4 yMixed = Matrix4x4.Transpose(yRowDifferences);

        _x = x;
        _y = y;
        UCurvature = GetSecondDifference(ref xRows, ref yRows);
        VCurvature = GetSecondDifference(ref GetRows(ref xColumns), ref GetRows(ref yColumns));
        Twist = GetMixedDifference(ref GetRows(ref xMixed), ref GetRows(ref yMixed));
        PixelSpan = GetPixelSpan(ref xRows, ref yRows);
    }

    /// <summary>
    /// Gets the length of the largest second difference of the control net along u, its rows.
    /// </summary>
    public float UCurvature { get; }

    /// <summary>
    /// Gets the length of the largest second difference of the control net along v, its columns.
    /// </summary>
    public float VCurvature { get; }

    /// <summary>
    /// Gets the length of the largest mixed difference p(i+1)(j+1) − p(i+1)j − pi(j+1) + pij of the control net.
    /// </summary>
    public float Twist { get; }

    /// <summary>
    /// Gets the larger side, in pixels, of the box around the control points.
    /// </summary>
    public float PixelSpan { get; }

    /// <summary>
    /// Returns the curve of the surface along v at the u whose Bernstein weights are <paramref name="uWeights"/>.
    /// </summary>
    public SnapCubicCurve GetCurveAt(Vector4 uWeights) => new(Vector4.Transform(uWeights, _x), Vector4.Transform(uWeights, _y));

    private static ref Vector4 GetRows(ref Matrix4x4 matrix) => ref Unsafe.As<Matrix4x4, Vector4>(ref matrix);

    /// <summary>
    /// Returns the largest of the four values of <paramref name="vector"/>.
    /// </summary>
    private static float GetLargest(Vector4 vector) => MathF.Max(MathF.Max(vector.X, vector.Y), MathF.Max(vector.Z, vector.W));

    /// <summary>
    /// Returns the length of the largest second difference r(i) − 2·r(i+1) + r(i+2) of the rows of the coordinate
    /// matrices whose first rows are <paramref name="xRows"/> and <paramref name="yRows"/>.
    /// </summary>
    private static float GetSecondDifference(ref Vector4 xRows, ref Vector4 yRows)
    {
        Vector4 largest = Vector4.Zero;

        for (int row = 0; row < BezierOrder - 2; row++)
        {
            Vector4 differenceX = Unsafe.Add(ref xRows, row) - (2 * Unsafe.Add(ref xRows, row + 1)) + Unsafe.Add(ref xRows, row + 2);
            Vector4 differenceY = Unsafe.Add(ref yRows, row) - (2 * Unsafe.Add(ref yRows, row + 1)) + Unsafe.Add(ref yRows, row + 2);
            largest = Vector4.Max(largest, (differenceX * differenceX) + (differenceY * differenceY));
        }

        return MathF.Sqrt(GetLargest(largest));
    }

    /// <summary>
    /// Returns the length of the largest difference r(i+1) − r(i) of the rows of the transposed row differences whose
    /// first rows are <paramref name="xRows"/> and <paramref name="yRows"/>: the mixed differences of the control net.
    /// </summary>
    private static float GetMixedDifference(ref Vector4 xRows, ref Vector4 yRows)
    {
        Vector4 largest = Vector4.Zero;

        for (int row = 0; row < BezierOrder - 1; row++)
        {
            Vector4 differenceX = Unsafe.Add(ref xRows, row + 1) - Unsafe.Add(ref xRows, row);
            Vector4 differenceY = Unsafe.Add(ref yRows, row + 1) - Unsafe.Add(ref yRows, row);
            largest = Vector4.Max(largest, (differenceX * differenceX) + (differenceY * differenceY));
        }

        return MathF.Sqrt(GetLargest(largest));
    }

    /// <summary>
    /// Returns the differences r(i+1) − r(i) of the rows from <paramref name="rows"/> as the first three rows of a
    /// matrix, the last row zero.
    /// </summary>
    private static Matrix4x4 GetRowDifferences(ref Vector4 rows)
    {
        Matrix4x4 differences = default;
        ref Vector4 differenceRows = ref GetRows(ref differences);

        for (int row = 0; row < BezierOrder - 1; row++)
        {
            Unsafe.Add(ref differenceRows, row) = Unsafe.Add(ref rows, row + 1) - Unsafe.Add(ref rows, row);
        }

        return differences;
    }

    /// <summary>
    /// Returns the larger side of the box around the points whose coordinates are the rows from
    /// <paramref name="xRows"/> and <paramref name="yRows"/>, rounded up to whole pixels.
    /// </summary>
    private static float GetPixelSpan(ref Vector4 xRows, ref Vector4 yRows)
    {
        Vector4 minimumX = xRows;
        Vector4 maximumX = xRows;
        Vector4 minimumY = yRows;
        Vector4 maximumY = yRows;

        for (int row = 1; row < BezierOrder; row++)
        {
            minimumX = Vector4.Min(minimumX, Unsafe.Add(ref xRows, row));
            maximumX = Vector4.Max(maximumX, Unsafe.Add(ref xRows, row));
            minimumY = Vector4.Min(minimumY, Unsafe.Add(ref yRows, row));
            maximumY = Vector4.Max(maximumY, Unsafe.Add(ref yRows, row));
        }

        float width = GetLargest(maximumX) + GetLargest(-minimumX);
        float height = GetLargest(maximumY) + GetLargest(-minimumY);

        return MathF.Ceiling(MathF.Max(width, height));
    }
}
