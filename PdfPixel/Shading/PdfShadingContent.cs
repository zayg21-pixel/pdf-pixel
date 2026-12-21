using PdfPixel.Geometry;

namespace PdfPixel.Shading;

/// <summary>
/// The geometry of a shading, one class per shading type (ISO 32000-2 8.7.4.5): a function domain, an axial or radial
/// gradient, a triangle mesh or a patch mesh, in shading space.
/// </summary>
public abstract class PdfShadingContent
{
    /// <summary>
    /// Initializes the content with the area its geometry covers.
    /// </summary>
    private protected PdfShadingContent(PdfRectangle? bounds) => Bounds = bounds;

    /// <summary>
    /// Gets the area the geometry covers in shading space, or <see langword="null"/> when it reaches everywhere.
    /// </summary>
    public PdfRectangle? Bounds { get; }
}
