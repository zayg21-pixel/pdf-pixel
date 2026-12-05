using PdfPixel.Objects;
using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Geometry;

/// <summary>
/// A point defined by its X and Y coordinates.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PdfPoint : IEquatable<PdfPoint>
{
    /// <summary>
    /// Initializes a new <see cref="PdfPoint"/> from its coordinates.
    /// </summary>
    public PdfPoint(float x, float y)
    {
        X = x;
        Y = y;
    }

    /// <summary>
    /// X coordinate.
    /// </summary>
    public float X { get; }

    /// <summary>
    /// Y coordinate.
    /// </summary>
    public float Y { get; }

    /// <summary>
    /// The point at the origin.
    /// </summary>
    public static PdfPoint Empty { get; } = new(0, 0);

    /// <summary>
    /// Whether this point equals <see cref="Empty"/>.
    /// </summary>
    public bool IsEmpty => this == Empty;

    /// <summary>
    /// Creates a <see cref="PdfPoint"/> from a 2-element PDF array.
    /// Returns null if the array is not defined or has insufficient elements.
    /// </summary>
    internal static PdfPoint? FromArray(PdfArray? array)
    {
        if (array == null || array.Count < 2)
        {
            return null;
        }

        return new PdfPoint(array.GetFloatOrDefault(0), array.GetFloatOrDefault(1));
    }

    /// <summary>
    /// Parses an array of alternating x and y coordinates into points.
    /// </summary>
    /// <param name="pointArray">The coordinate array, or null.</param>
    /// <returns>The parsed points, or an empty array if <paramref name="pointArray"/> is null. A trailing unpaired coordinate is ignored.</returns>
    internal static PdfPoint[] ParsePoints(PdfArray? pointArray)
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
    /// Returns the distance between <paramref name="first"/> and <paramref name="second"/>.
    /// </summary>
    public static float Distance(in PdfPoint first, in PdfPoint second)
        => Vector2.Distance(AsVector2(first), AsVector2(second));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector2 AsVector2(in PdfPoint point) => Unsafe.As<PdfPoint, Vector2>(ref Unsafe.AsRef(in point));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static PdfPoint AsPdfPoint(Vector2 vector) => Unsafe.As<Vector2, PdfPoint>(ref vector);

    /// <inheritdoc/>
    public bool Equals(PdfPoint other) => X == other.X && Y == other.Y;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is PdfPoint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Y);

    /// <summary>
    /// Determines whether two points have the same coordinates.
    /// </summary>
    public static bool operator ==(in PdfPoint left, in PdfPoint right) => left.Equals(right);

    /// <summary>
    /// Determines whether two points have different coordinates.
    /// </summary>
    public static bool operator !=(in PdfPoint left, in PdfPoint right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
        => $"[{X.ToString(CultureInfo.InvariantCulture)} {Y.ToString(CultureInfo.InvariantCulture)}]";
}
