namespace PdfPixel.Snap.Shading;

/// <summary>
/// A mesh triangle and the rows it may claim pixels in.
/// </summary>
internal readonly struct SnapMeshTriangleRows
{
    /// <summary>
    /// Initializes the rows from <paramref name="top"/> up to <paramref name="bottom"/> of triangle
    /// <paramref name="triangle"/>.
    /// </summary>
    public SnapMeshTriangleRows(int triangle, int top, int bottom)
    {
        Triangle = triangle;
        Top = top;
        Bottom = bottom;
    }

    /// <summary>
    /// Gets the index of the triangle in its mesh.
    /// </summary>
    public int Triangle { get; }

    /// <summary>
    /// Gets the first row.
    /// </summary>
    public int Top { get; }

    /// <summary>
    /// Gets the row below the last.
    /// </summary>
    public int Bottom { get; }
}
