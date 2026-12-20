using PdfPixel.Color.ColorSpace;
using PdfPixel.Shading.Decoding;

namespace PdfPixel.Shading.Builder;

/// <summary>
/// Decodes PDF shading models into the sources they are drawn from: function-based (type 1), axial (type 2), radial
/// (type 3), Gouraud (type 4/5), Coons (type 6) and tensor-product (type 7) shadings.
/// </summary>
internal static partial class PdfShadingBuilder
{
    /// <summary>
    /// Decodes the source of a shading: its color function and the geometry of its type, which stays null when the
    /// shading is invalid.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="colorSpace">Color space the shading specifies its colors in.</param>
    /// <param name="observer">Execution observer for progress and cancellation.</param>
    public static PdfShadingSource Build(PdfShading shading, PdfColorSpaceConverter colorSpace, IPdfExecutionObserver? observer)
    {
        PdfPalette? palette = null;
        PdfColorSpaceConverter sourceColorSpace = colorSpace;

        if (colorSpace is PdfIndexedColorSpaceConverter indexedColorSpace)
        {
            palette = indexedColorSpace.Palette;
            sourceColorSpace = indexedColorSpace.BaseColorSpace;
        }

        MeshColorResolver colorResolver = new(shading, palette, sourceColorSpace.Components);
        PdfShadingFunction? function = null;

        if (shading.Functions.Length > 0)
        {
            function = new PdfShadingFunction(shading.Functions, palette, sourceColorSpace.Components);
        }

        PdfFunctionDomain? functionDomain = null;
        PdfAxialGradient? axial = null;
        PdfRadialGradient? radial = null;
        PdfTriangleMesh? triangles = null;
        PdfPatchMesh? patches = null;

        switch (shading.ShadingType)
        {
            case PdfShadingType.FunctionBased:
            {
                functionDomain = BuildFunctionDomain(shading);
                break;
            }
            case PdfShadingType.Axial:
            {
                axial = BuildAxialGradient(shading);
                break;
            }
            case PdfShadingType.Radial:
            {
                radial = BuildRadialGradient(shading);
                break;
            }
            case PdfShadingType.FreeFormGouraud:
            case PdfShadingType.LatticeFormGouraud:
            {
                triangles = BuildTriangleMesh(shading, colorResolver, observer);
                break;
            }
            case PdfShadingType.CoonsPatchMesh:
            case PdfShadingType.TensorProductPatchMesh:
            {
                patches = BuildPatchMesh(shading, colorResolver, observer);
                break;
            }
        }

        return new PdfShadingSource(
            shading.ShadingType,
            sourceColorSpace,
            function,
            shading.BoundingBox,
            shading.AntiAlias,
            functionDomain,
            axial,
            radial,
            triangles,
            patches);
    }
}
