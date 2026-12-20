using PdfPixel.Geometry;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The parameter t of an axial or radial shading over shading space.
/// </summary>
internal interface ISnapShadingParameter
{
    /// <summary>
    /// Returns t at <paramref name="point"/>, from 0 to 1, or <see langword="null"/> where the shading paints nothing.
    /// </summary>
    float? GetParameter(in PdfPoint point);
}
