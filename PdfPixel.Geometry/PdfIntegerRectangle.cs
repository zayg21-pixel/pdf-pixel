using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Geometry;

/// <summary>
/// An integer-valued rectangle defined by its left, top, right, and bottom edges.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PdfIntegerRectangle : IEquatable<PdfIntegerRectangle>
{
    /// <summary>
    /// Initializes a new <see cref="PdfIntegerRectangle"/> from its edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfIntegerRectangle(int left, int top, int right, int bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>
    /// Left edge.
    /// </summary>
    public int Left { get; }

    /// <summary>
    /// Top edge.
    /// </summary>
    public int Top { get; }

    /// <summary>
    /// Right edge.
    /// </summary>
    public int Right { get; }

    /// <summary>
    /// Bottom edge.
    /// </summary>
    public int Bottom { get; }

    /// <summary>
    /// Distance between <see cref="Left"/> and <see cref="Right"/>.
    /// </summary>
    public int Width
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Right - Left;
    }

    /// <summary>
    /// Distance between <see cref="Top"/> and <see cref="Bottom"/>.
    /// </summary>
    public int Height
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Bottom - Top;
    }

    /// <summary>
    /// The empty rectangle, with all edges at 0.
    /// </summary>
    public static PdfIntegerRectangle Empty { get; } = new(0, 0, 0, 0);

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
    /// Returns the overlapping region of <paramref name="a"/> and <paramref name="b"/>, or <see cref="Empty"/> when they do not overlap.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PdfIntegerRectangle Intersect(in PdfIntegerRectangle a, in PdfIntegerRectangle b)
    {
        if (!IntersectsWithInclusive(a, b))
        {
            return Empty;
        }

        return new PdfIntegerRectangle(
            Math.Max(a.Left, b.Left),
            Math.Max(a.Top, b.Top),
            Math.Min(a.Right, b.Right),
            Math.Min(a.Bottom, b.Bottom));
    }

    /// <summary>
    /// Returns this rectangle moved by <paramref name="x"/> and <paramref name="y"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfIntegerRectangle Offset(int x, int y) => new(Left + x, Top + y, Right + x, Bottom + y);

    /// <summary>
    /// Returns this rectangle grown by <paramref name="amount"/> on every edge.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfIntegerRectangle Inflate(int amount) => new(Left - amount, Top - amount, Right + amount, Bottom + amount);

    /// <summary>
    /// Whether <paramref name="point"/> lies within this rectangle, counting the left and top edges
    /// but not the right and bottom ones.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(in PdfIntegerPoint point)
        => point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;

    /// <summary>
    /// Returns a <see cref="PdfRectangle"/> with the same edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfRectangle ToRectangle() => new(Left, Top, Right, Bottom);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IntersectsWithInclusive(in PdfIntegerRectangle a, in PdfIntegerRectangle b)
        => a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(PdfIntegerRectangle other)
        => Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public override bool Equals(object? obj) => obj is PdfIntegerRectangle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Left, Top, Right, Bottom);

    /// <summary>
    /// Determines whether two rectangles have the same edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(in PdfIntegerRectangle left, in PdfIntegerRectangle right) => left.Equals(right);

    /// <summary>
    /// Determines whether two rectangles have different edges.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(in PdfIntegerRectangle left, in PdfIntegerRectangle right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
        => $"[{Left.ToString(CultureInfo.InvariantCulture)} {Top.ToString(CultureInfo.InvariantCulture)} {Right.ToString(CultureInfo.InvariantCulture)} {Bottom.ToString(CultureInfo.InvariantCulture)}]";
}
