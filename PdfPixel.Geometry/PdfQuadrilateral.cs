using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Geometry;

/// <summary>
/// A quadrilateral defined by its four corners in order around it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct PdfQuadrilateral
{
    /// <summary>
    /// Initializes a new <see cref="PdfQuadrilateral"/> from its corners in order around it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfQuadrilateral(in PdfPoint first, in PdfPoint second, in PdfPoint third, in PdfPoint fourth)
    {
        First = first;
        Second = second;
        Third = third;
        Fourth = fourth;
    }

    /// <summary>
    /// First corner.
    /// </summary>
    public PdfPoint First { get; }

    /// <summary>
    /// Second corner, after <see cref="First"/>.
    /// </summary>
    public PdfPoint Second { get; }

    /// <summary>
    /// Third corner, opposite <see cref="First"/>.
    /// </summary>
    public PdfPoint Third { get; }

    /// <summary>
    /// Fourth corner, between <see cref="Third"/> and <see cref="First"/>.
    /// </summary>
    public PdfPoint Fourth { get; }

    /// <summary>
    /// Gets the axis-aligned bounding box of the corners.
    /// </summary>
    public PdfRectangle Bounds
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            float left = Math.Min(Math.Min(First.X, Second.X), Math.Min(Third.X, Fourth.X));
            float top = Math.Min(Math.Min(First.Y, Second.Y), Math.Min(Third.Y, Fourth.Y));
            float right = Math.Max(Math.Max(First.X, Second.X), Math.Max(Third.X, Fourth.X));
            float bottom = Math.Max(Math.Max(First.Y, Second.Y), Math.Max(Third.Y, Fourth.Y));

            return new PdfRectangle(left, top, right, bottom);
        }
    }
}
