using PdfPixel.Geometry;

namespace PdfPixel.Commands;

/// <summary>
/// The recorded content of one host and the group it is drawn through.
/// </summary>
public interface IPdfGroupContent
{
    /// <summary>
    /// Gets the recorded commands.
    /// </summary>
    PdfCommandRecorder Recording { get; }

    /// <summary>
    /// Gets the group the commands are drawn through.
    /// </summary>
    PdfGroup Group { get; }

    /// <summary>
    /// Gets the area the commands paint, in the space the group is drawn in, or <see langword="null"/> when it is not
    /// bounded.
    /// </summary>
    PdfRectangle? Bounds { get; }
}
