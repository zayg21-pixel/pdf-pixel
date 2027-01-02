using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Geometry;

/// <summary>
/// A 2D affine transformation matrix with 6 operands.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PdfMatrix : IEquatable<PdfMatrix>
{
    /// <summary>
    /// Initializes a new <see cref="PdfMatrix"/> from its 6 operands.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfMatrix(float scaleX, float skewX, float translateX, float skewY, float scaleY, float translateY)
    {
        ScaleX = scaleX;
        SkewY = skewY;
        SkewX = skewX;
        ScaleY = scaleY;
        TranslateX = translateX;
        TranslateY = translateY;
    }

    /// <summary>
    /// Horizontal scale.
    /// </summary>
    public float ScaleX { get; }

    /// <summary>
    /// Vertical skew.
    /// </summary>
    public float SkewY { get; }

    /// <summary>
    /// Horizontal skew.
    /// </summary>
    public float SkewX { get; }

    /// <summary>
    /// Vertical scale.
    /// </summary>
    public float ScaleY { get; }

    /// <summary>
    /// Horizontal translation.
    /// </summary>
    public float TranslateX { get; }

    /// <summary>
    /// Vertical translation.
    /// </summary>
    public float TranslateY { get; }

    /// <summary>
    /// The identity matrix.
    /// </summary>
    public static PdfMatrix Identity { get; } = new(1, 0, 0, 0, 1, 0);

    /// <summary>
    /// Whether this matrix equals <see cref="Identity"/>.
    /// </summary>
    public bool IsIdentity
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return ScaleX == 1f
                && ScaleY == 1f
                && SkewX == 0f
                && SkewY == 0f
                && TranslateX == 0f
                && TranslateY == 0f;
        }
    }

    /// <summary>
    /// Whether this matrix has no skew, i.e. it only scales and translates.
    /// </summary>
    public bool IsAxisAligned
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => SkewX == 0 && SkewY == 0;
    }

    /// <summary>
    /// Determinant of the linear part: the factor by which this matrix scales areas, negative when it mirrors.
    /// </summary>
    public float Determinant
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (ScaleX * ScaleY) - (SkewX * SkewY);
    }

    /// <summary>
    /// Returns the length one unit along each axis of the source space has after this matrix maps it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfSize GetAxisLengths()
    {
        float xAxisLength = MathF.Sqrt((ScaleX * ScaleX) + (SkewY * SkewY));
        float yAxisLength = MathF.Sqrt((SkewX * SkewX) + (ScaleY * ScaleY));

        return new PdfSize(xAxisLength, yAxisLength);
    }

    /// <summary>
    /// Creates a matrix that translates points by <paramref name="translateX"/> and <paramref name="translateY"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfMatrix CreateTranslation(float translateX, float translateY) => new(1, 0, translateX, 0, 1, translateY);

    /// <summary>
    /// Creates a matrix that scales points by <paramref name="scaleX"/> and <paramref name="scaleY"/> about the origin.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfMatrix CreateScale(float scaleX, float scaleY) => new(scaleX, 0, 0, 0, scaleY, 0);

    /// <summary>
    /// Creates a matrix that scales points by <paramref name="scaleX"/>/<paramref name="scaleY"/> and then
    /// translates them by <paramref name="translateX"/>/<paramref name="translateY"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfMatrix CreateScaleTranslation(float scaleX, float scaleY, float translateX, float translateY) => new(scaleX, 0, translateX, 0, scaleY, translateY);

    /// <summary>
    /// Creates a matrix that rotates points about the origin by <paramref name="radians"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfMatrix CreateRotation(float radians)
    {
        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);

        return new PdfMatrix(cos, -sin, 0, sin, cos, 0);
    }

    /// <summary>
    /// Creates a matrix that rotates points about the origin by <paramref name="degrees"/>.
    /// Multiples of 90 degrees give exact quarter turns.
    /// </summary>
    public static PdfMatrix CreateRotationDegrees(float degrees)
    {
        float turn = degrees % 360f;

        return turn switch
        {
            0f => Identity,
            90f or -270f => new PdfMatrix(0, -1, 0, 1, 0, 0),
            180f or -180f => new PdfMatrix(-1, 0, 0, 0, -1, 0),
            270f or -90f => new PdfMatrix(0, 1, 0, -1, 0, 0),
            _ => CreateRotation(turn * MathF.PI / 180f)
        };
    }

    /// <summary>
    /// Combines two matrices, equivalent to applying <paramref name="second"/> first and then <paramref name="first"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfMatrix Concat(in PdfMatrix first, in PdfMatrix second)
    {
        if (first.IsIdentity)
        {
            return second;
        }

        if (second.IsIdentity)
        {
            return first;
        }

        return AsPdfMatrix(AsMatrix3x2(second) * AsMatrix3x2(first));
    }

    /// <summary>
    /// Returns the matrix equivalent to applying <paramref name="matrix"/> first, then this matrix.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfMatrix PreConcat(in PdfMatrix matrix) => Concat(this, matrix);

    /// <summary>
    /// Returns the matrix equivalent to applying this matrix first, then <paramref name="matrix"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfMatrix PostConcat(in PdfMatrix matrix) => Concat(matrix, this);

    /// <summary>
    /// Returns this matrix with its translation replaced.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfMatrix WithTranslation(float translateX, float translateY) => new(ScaleX, SkewX, translateX, SkewY, ScaleY, translateY);

    /// <summary>
    /// Transforms <paramref name="point"/> by this matrix.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfPoint MapPoint(in PdfPoint point)
    {
        if (IsIdentity)
        {
            return point;
        }

        return PdfPoint.AsPdfPoint(Vector2.Transform(PdfPoint.AsVector2(point), AsMatrix3x2(this)));
    }

    /// <summary>
    /// Transforms <paramref name="vector"/> by this matrix, translation included.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Vector2 MapVector2(Vector2 vector)
    {
        if (IsIdentity)
        {
            return vector;
        }

        return Vector2.Transform(vector, AsMatrix3x2(this));
    }

    /// <summary>
    /// Transforms <paramref name="rect"/> by this matrix, returning the axis-aligned bounding box of its
    /// transformed corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfRectangle MapRect(in PdfRectangle rect)
    {
        if (IsIdentity)
        {
            return rect;
        }

        return MapQuadrilateral(rect).Bounds;
    }

    /// <summary>
    /// Transforms the corners of <paramref name="rect"/> by this matrix, in order from its left top corner through
    /// its right top, right bottom and left bottom corners.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfQuadrilateral MapQuadrilateral(in PdfRectangle rect)
    {
        return new(
            MapPoint(new PdfPoint(rect.Left, rect.Top)),
            MapPoint(new PdfPoint(rect.Right, rect.Top)),
            MapPoint(new PdfPoint(rect.Right, rect.Bottom)),
            MapPoint(new PdfPoint(rect.Left, rect.Bottom)));
    }

    /// <summary>
    /// Computes the inverse of this matrix. Returns <see cref="Identity"/> when this matrix is singular
    /// (its determinant is zero) and has no inverse.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfMatrix Invert()
    {
        if (!Matrix3x2.Invert(AsMatrix3x2(this), out Matrix3x2 inverse))
        {
            return Identity;
        }

        return AsPdfMatrix(inverse);
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(PdfMatrix other)
    {
        return ScaleX == other.ScaleX
            && SkewX == other.SkewX
            && TranslateX == other.TranslateX
            && SkewY == other.SkewY
            && ScaleY == other.ScaleY
            && TranslateY == other.TranslateY;
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is PdfMatrix other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(ScaleX, SkewX, TranslateX, SkewY, ScaleY, TranslateY);

    /// <summary>
    /// Determines whether two matrices have the same operands.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(in PdfMatrix left, in PdfMatrix right) => left.Equals(right);

    /// <summary>
    /// Determines whether two matrices have different operands.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(in PdfMatrix left, in PdfMatrix right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
        => $"[{ScaleX.ToString(CultureInfo.InvariantCulture)} {SkewY.ToString(CultureInfo.InvariantCulture)} {SkewX.ToString(CultureInfo.InvariantCulture)} {ScaleY.ToString(CultureInfo.InvariantCulture)} {TranslateX.ToString(CultureInfo.InvariantCulture)} {TranslateY.ToString(CultureInfo.InvariantCulture)}]";

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Matrix3x2 AsMatrix3x2(in PdfMatrix matrix) => Unsafe.As<PdfMatrix, Matrix3x2>(ref Unsafe.AsRef(in matrix));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfMatrix AsPdfMatrix(Matrix3x2 matrix) => Unsafe.As<Matrix3x2, PdfMatrix>(ref matrix);
}
