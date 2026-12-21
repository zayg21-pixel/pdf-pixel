using PdfPixel.Geometry;
using PdfPixel.Snap.Transparency;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Where and how one shading draw paints, whatever samples its colors.
/// </summary>
internal readonly struct SnapShadingArea
{
    /// <summary>
    /// Initializes the area of a shading painting within <paramref name="bounds"/>, and within <paramref name="box"/>
    /// when it has one, over the converted <paramref name="background"/> when it has one, composited as
    /// <paramref name="element"/>.
    /// </summary>
    public SnapShadingArea(PdfSnapSurface surface, in PdfIntegerRectangle bounds, SnapShadingBox? box, float[]? background, in SnapElement element)
    {
        Surface = surface;
        Bounds = bounds;
        Box = box;
        Background = background;
        Element = element;
    }

    /// <summary>
    /// Gets the surface painted on.
    /// </summary>
    public PdfSnapSurface Surface { get; }

    /// <summary>
    /// Gets the pixels the shading can paint.
    /// </summary>
    public PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets the shading's bounding box on the device, or <see langword="null"/> when it has none.
    /// </summary>
    public SnapShadingBox? Box { get; }

    /// <summary>
    /// Gets the background in the target's components, or <see langword="null"/> when it has none.
    /// </summary>
    public float[]? Background { get; }

    /// <summary>
    /// Gets what every row of the shading composites with.
    /// </summary>
    public SnapElement Element { get; }
}
