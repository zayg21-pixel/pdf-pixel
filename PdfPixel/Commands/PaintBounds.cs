using PdfPixel.Geometry;

namespace PdfPixel.Commands;

/// <summary>
/// Operations on the area a command paints, where <see langword="null"/> stands for unbounded.
/// </summary>
internal static class PaintBounds
{
    /// <summary>
    /// Returns the area <paramref name="recording"/> paints drawn through <paramref name="group"/>, in the space the
    /// group is drawn in: the group's bounds intersected with the recording's mapped by the group's matrix.
    /// </summary>
    public static PdfRectangle? GetGroupBounds(PdfCommandRecorder recording, PdfGroup group)
    {
        PdfRectangle? contentBounds = recording.Bounds;

        if (contentBounds != null)
        {
            return PdfRectangle.Intersect(group.Bounds,group.Matrix.MapRect(contentBounds.Value));
        }
        else
        {
            return group.Bounds;
        }
    }
}
