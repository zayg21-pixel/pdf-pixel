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
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
    public bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => this == Empty;
    }

    /// <summary>
    /// Returns the distance between <paramref name="first"/> and <paramref name="second"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Distance(in PdfPoint first, in PdfPoint second)
        => Vector2.Distance(AsVector2(first), AsVector2(second));

    /// <summary>
    /// Returns the squared distance between <paramref name="first"/> and <paramref name="second"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float DistanceSquared(in PdfPoint first, in PdfPoint second)
    {
        float distanceX = first.X - second.X;
        float distanceY = first.Y - second.Y;

        return (distanceX * distanceX) + (distanceY * distanceY);
    }

    /// <summary>
    /// Returns the point halfway between <paramref name="first"/> and <paramref name="second"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfPoint Midpoint(in PdfPoint first, in PdfPoint second)
        => new((first.X + second.X) / 2f, (first.Y + second.Y) / 2f);

    /// <summary>
    /// Returns <paramref name="point"/> reflected through <paramref name="about"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfPoint Reflect(in PdfPoint point, in PdfPoint about)
        => new((2f * about.X) - point.X, (2f * about.Y) - point.Y);

    /// <summary>
    /// Reinterprets <paramref name="point"/> as a <see cref="Vector2"/> with the same coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 AsVector2(in PdfPoint point) => Unsafe.As<PdfPoint, Vector2>(ref Unsafe.AsRef(in point));

    /// <summary>
    /// Reinterprets <paramref name="vector"/> as a <see cref="PdfPoint"/> with the same coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfPoint AsPdfPoint(Vector2 vector) => Unsafe.As<Vector2, PdfPoint>(ref vector);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(PdfPoint other) => X == other.X && Y == other.Y;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is PdfPoint other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Y);

    /// <summary>
    /// Determines whether two points have the same coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(in PdfPoint left, in PdfPoint right) => left.Equals(right);

    /// <summary>
    /// Determines whether two points have different coordinates.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(in PdfPoint left, in PdfPoint right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
        => $"[{X.ToString(CultureInfo.InvariantCulture)} {Y.ToString(CultureInfo.InvariantCulture)}]";
}
