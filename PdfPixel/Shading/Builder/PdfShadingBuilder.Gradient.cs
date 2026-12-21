using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Shading.Builder;

internal static partial class PdfShadingBuilder
{
    private const int AxialCoordinateCount = 4;
    private const int RadialCoordinateCount = 6;

    /// <summary>
    /// Builds the geometry of an axial (Type 2) shading, or null when its coordinates or function are missing.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    public static PdfAxialGradient? BuildAxialGradient(PdfShadingDictionary shading)
    {
        if (shading.Coordinates?.Length != AxialCoordinateCount || shading.Functions.Length == 0)
        {
            return null;
        }

        PdfPoint start = new(shading.Coordinates[0], shading.Coordinates[1]);
        PdfPoint end = new(shading.Coordinates[2], shading.Coordinates[3]);

        return new PdfAxialGradient(start, end, GetParameterDomain(shading), shading.ExtendStart, shading.ExtendEnd);
    }

    /// <summary>
    /// Builds the geometry of a radial (Type 3) shading, or null when its coordinates or function are missing.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    public static PdfRadialGradient? BuildRadialGradient(PdfShadingDictionary shading)
    {
        if (shading.Coordinates?.Length != RadialCoordinateCount || shading.Functions.Length == 0)
        {
            return null;
        }

        PdfPoint center0 = new(shading.Coordinates[0], shading.Coordinates[1]);
        PdfPoint center1 = new(shading.Coordinates[3], shading.Coordinates[4]);

        return new PdfRadialGradient(
            center0,
            shading.Coordinates[2],
            center1,
            shading.Coordinates[5],
            GetParameterDomain(shading),
            shading.ExtendStart,
            shading.ExtendEnd);
    }

    /// <summary>
    /// Returns the function input range t from 0 to 1 maps to: Domain, [0 1] by default.
    /// </summary>
    private static PdfRange GetParameterDomain(PdfShadingDictionary shading)
    {
        if (shading.Domain?.Length >= 1)
        {
            return shading.Domain[0];
        }
        else
        {
            return new PdfRange(0f, 1f);
        }
    }
}
