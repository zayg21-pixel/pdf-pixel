using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Geometry;

/// <summary>
/// A rectangle defined by its left, top, right, and bottom edges.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PdfRectangle : IEquatable<PdfRectangle>
{
    /// <summary>
    /// Initializes a new <see cref="PdfRectangle"/> from its edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfRectangle(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>
    /// Left edge.
    /// </summary>
    public float Left { get; }

    /// <summary>
    /// Top edge.
    /// </summary>
    public float Top { get; }

    /// <summary>
    /// Right edge.
    /// </summary>
    public float Right { get; }

    /// <summary>
    /// Bottom edge.
    /// </summary>
    public float Bottom { get; }

    /// <summary>
    /// Distance between <see cref="Left"/> and <see cref="Right"/>.
    /// </summary>
    public float Width
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Right - Left;
    }

    /// <summary>
    /// Distance between <see cref="Top"/> and <see cref="Bottom"/>.
    /// </summary>
    public float Height
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Bottom - Top;
    }

    /// <summary>
    /// Returns the size this rectangle covers after <paramref name="rotation"/> and <paramref name="scale"/>,
    /// with <see cref="Width"/> and <see cref="Height"/> swapped on a quarter turn.
    /// </summary>
    /// <param name="rotation">Clockwise rotation in degrees; must be a multiple of 90.</param>
    /// <param name="scale">Uniform scale applied to both dimensions.</param>
    public PdfSize GetTransformedSize(int rotation = 0, float scale = 1f)
    {
        PdfRotationUtilities.Validate(rotation, nameof(rotation));

        bool isQuarterTurn = PdfRotationUtilities.Normalize(rotation) % 180 != 0;

        return new PdfSize(
            (isQuarterTurn ? Height : Width) * scale,
            (isQuarterTurn ? Width : Height) * scale);
    }

    /// <summary>
    /// Midpoint between <see cref="Left"/> and <see cref="Right"/>.
    /// </summary>
    public float MidX
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (Left + Right) / 2f;
    }

    /// <summary>
    /// Midpoint between <see cref="Top"/> and <see cref="Bottom"/>.
    /// </summary>
    public float MidY
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (Top + Bottom) / 2f;
    }

    /// <summary>
    /// The empty rectangle, with all edges at 0.
    /// </summary>
    public static PdfRectangle Empty { get; } = new(0, 0, 0, 0);

    /// <summary>
    /// Whether this rectangle equals <see cref="Empty"/>.
    /// </summary>
    public bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => this == Empty;
    }

    /// <summary>
    /// Whether both <see cref="Width"/> and <see cref="Height"/> are positive.
    /// </summary>
    public bool HasArea
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Width > 0 && Height > 0;
    }

    /// <summary>
    /// Creates a rectangle with its top-left corner at <paramref name="left"/>, <paramref name="top"/>
    /// and the given <paramref name="width"/> and <paramref name="height"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfRectangle FromLocationAndSize(float left, float top, float width, float height)
        => new(left, top, left + width, top + height);

    /// <summary>
    /// Creates a rectangle with its top-left corner at <paramref name="location"/> and the given <paramref name="size"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfRectangle FromLocationAndSize(in PdfPoint location, in PdfSize size)
        => new(location.X, location.Y, location.X + size.Width, location.Y + size.Height);

    /// <summary>
    /// Creates the smallest <see cref="PdfRectangle"/> containing every point in <paramref name="points"/>.
    /// Returns null when <paramref name="points"/> is empty.
    /// </summary>
    public static PdfRectangle? FromPoints(IEnumerable<PdfPoint> points)
    {
        if (points == null)
        {
            throw new ArgumentNullException(nameof(points));
        }

        var hasBounds = false;
        float left = 0;
        float top = 0;
        float right = 0;
        float bottom = 0;

        foreach (PdfPoint point in points)
        {
            if (!hasBounds)
            {
                left = point.X;
                right = point.X;
                top = point.Y;
                bottom = point.Y;
                hasBounds = true;
                continue;
            }

            left = Math.Min(left, point.X);
            right = Math.Max(right, point.X);
            top = Math.Min(top, point.Y);
            bottom = Math.Max(bottom, point.Y);
        }

        return hasBounds ? new PdfRectangle(left, top, right, bottom) : null;
    }

    /// <summary>
    /// Returns the overlapping region of <paramref name="a"/> and <paramref name="b"/>, or <see cref="Empty"/> when they do not overlap.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfRectangle Intersect(in PdfRectangle a, in PdfRectangle b)
    {
        if (!IntersectsWith(a, b))
        {
            return Empty;
        }

        return new PdfRectangle(
            Math.Max(a.Left, b.Left),
            Math.Max(a.Top, b.Top),
            Math.Min(a.Right, b.Right),
            Math.Min(a.Bottom, b.Bottom));
    }

    /// <summary>
    /// Returns the overlapping region of <paramref name="first"/> and <paramref name="second"/>, where
    /// <see langword="null"/> stands for unbounded: the other one when one is unbounded, and <see langword="null"/>
    /// when both are.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfRectangle? Intersect(PdfRectangle? first, PdfRectangle? second)
    {
        if (first == null)
        {
            return second;
        }
        else if (second == null)
        {
            return first;
        }
        else
        {
            return Intersect(first.Value, second.Value);
        }
    }

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> overlap, counting rectangles that only
    /// share an edge as overlapping.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IntersectsWith(in PdfRectangle a, in PdfRectangle b)
        => a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;

    /// <summary>
    /// Whether <paramref name="point"/> lies within this rectangle, counting the left and top edges
    /// but not the right and bottom ones.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(in PdfPoint point)
        => point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;

    /// <summary>
    /// Whether <paramref name="rect"/> lies entirely within this rectangle, edges included.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(in PdfRectangle rect)
        => Left <= rect.Left && Top <= rect.Top && Right >= rect.Right && Bottom >= rect.Bottom;

    /// <summary>
    /// Returns the squared distance from <paramref name="point"/> to the nearest point of this rectangle,
    /// 0 when it lies within it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float DistanceSquared(in PdfPoint point)
    {
        float distanceX = Math.Max(Math.Max(Left - point.X, point.X - Right), 0);
        float distanceY = Math.Max(Math.Max(Top - point.Y, point.Y - Bottom), 0);

        return (distanceX * distanceX) + (distanceY * distanceY);
    }

    /// <summary>
    /// Returns this rectangle grown by <paramref name="amount"/> on every edge.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfRectangle Inflate(float amount) => new(Left - amount, Top - amount, Right + amount, Bottom + amount);

    /// <summary>
    /// Returns the smallest rectangle that contains both <paramref name="a"/> and <paramref name="b"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfRectangle Union(in PdfRectangle a, in PdfRectangle b)
    {
        return new(
            Math.Min(a.Left, b.Left),
            Math.Min(a.Top, b.Top),
            Math.Max(a.Right, b.Right),
            Math.Max(a.Bottom, b.Bottom));
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(PdfRectangle other)
        => Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is PdfRectangle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);

    /// <summary>
    /// Determines whether two rectangles have the same edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(in PdfRectangle left, in PdfRectangle right) => left.Equals(right);

    /// <summary>
    /// Determines whether two rectangles have different edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(in PdfRectangle left, in PdfRectangle right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
        => $"[{Left.ToString(CultureInfo.InvariantCulture)} {Top.ToString(CultureInfo.InvariantCulture)} {Right.ToString(CultureInfo.InvariantCulture)} {Bottom.ToString(CultureInfo.InvariantCulture)}]";
}
