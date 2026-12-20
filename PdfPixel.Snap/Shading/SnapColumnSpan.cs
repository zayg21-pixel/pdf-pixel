using System;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The columns of a row from <see cref="Left"/> up to <see cref="Right"/>.
/// </summary>
internal readonly struct SnapColumnSpan
{
    public SnapColumnSpan(int left, int right)
    {
        Left = left;
        Right = right;
    }

    /// <summary>
    /// Gets the first column.
    /// </summary>
    public int Left { get; }

    /// <summary>
    /// Gets the column after the last.
    /// </summary>
    public int Right { get; }

    /// <summary>
    /// Gets whether the span holds no column.
    /// </summary>
    public bool IsEmpty => Right <= Left;

    /// <summary>
    /// Returns the columns both spans hold.
    /// </summary>
    public static SnapColumnSpan Intersect(in SnapColumnSpan first, in SnapColumnSpan second)
        => new(Math.Max(first.Left, second.Left), Math.Min(first.Right, second.Right));
}
