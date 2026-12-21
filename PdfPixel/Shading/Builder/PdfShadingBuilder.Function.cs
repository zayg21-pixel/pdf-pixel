using PdfPixel.Geometry;

namespace PdfPixel.Shading.Builder;

internal static partial class PdfShadingBuilder
{
    private const float DegenerateDomainSize = 1e-6f;

    /// <summary>
    /// Builds the domain and matrix of a function-based (Type 1) shading, or null when it has no function or its domain
    /// is degenerate.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    public static PdfFunctionDomain? BuildFunctionDomain(PdfShadingDictionary shading)
    {
        if (shading.Functions.Length == 0)
        {
            return null;
        }

        PdfRectangle domain = new(0f, 0f, 1f, 1f);

        if (shading.Domain?.Length >= 2)
        {
            domain = new PdfRectangle(shading.Domain[0].Min, shading.Domain[1].Min, shading.Domain[0].Max, shading.Domain[1].Max);
        }

        if (domain.Width < DegenerateDomainSize || domain.Height < DegenerateDomainSize)
        {
            return null;
        }

        PdfMatrix matrix = PdfMatrix.Identity;

        if (shading.Matrix != null)
        {
            matrix = shading.Matrix.Value;
        }

        return new PdfFunctionDomain(domain, matrix);
    }
}
