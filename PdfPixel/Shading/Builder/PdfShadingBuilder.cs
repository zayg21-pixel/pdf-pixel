using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Shading.Decoding;

namespace PdfPixel.Shading.Builder;


/// <summary>
/// Provides methods for building rendering primitives from PDF shading models.
/// Supports function-based (type 1), axial (type 2), radial (type 3),
/// Gouraud (type 4/5), Coons (type 6), and tensor-product (type 7) shadings.
/// </summary>
internal partial class PdfShadingBuilder
{
    private readonly ILogger<PdfShadingBuilder> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfShadingBuilder"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory for diagnostic output.</param>
    public PdfShadingBuilder(ILoggerFactory loggerFactory) => _logger = loggerFactory.CreateLogger<PdfShadingBuilder>();

    /// <summary>
    /// Builds the primitives for a shading, constructing the type-specific gradient, mesh, or image data.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="colorSpace">Color space the shading specifies its colors in.</param>
    /// <param name="parameters">Rendering parameters the shading is built with.</param>
    /// <param name="observer">Execution observer for progress and cancellation.</param>
    public PdfShadingContent Build(PdfShading shading, PdfColorSpaceConverter colorSpace, PdfRenderingParameters parameters, IPdfExecutionObserver? observer)
    {
        int functionSamples = parameters.DefaultFunctionSamples;
        PdfPalette? palette = (colorSpace as PdfIndexedColorSpaceConverter)?.Palette;
        int componentCount = PdfShadingContent.GetColorSpace(colorSpace).Components;

        PdfShadingImage? function = null;
        PdfAxialGradient? axial = null;
        PdfRadialGradient? radial = null;
        PdfVertices? mesh = null;

        switch (shading.ShadingType)
        {
            case PdfShadingType.FunctionBased:
            {
                function = BuildFunctionBased(shading, palette, componentCount, functionSamples, observer);
                break;
            }
            case PdfShadingType.Axial:
            {
                PdfShadingColorStops? axialColorStops = BuildShadingColorsAndStops(shading, palette, componentCount, functionSamples);
                if (axialColorStops != null)
                {
                    axial = BuildAxialGradient(shading, axialColorStops);
                }

                break;
            }
            case PdfShadingType.Radial:
            {
                PdfShadingColorStops? radialColorStops = BuildShadingColorsAndStops(shading, palette, componentCount, functionSamples);
                if (radialColorStops != null)
                {
                    radial = BuildRadialGradient(shading, radialColorStops);
                }

                break;
            }
            case PdfShadingType.FreeFormGouraud:
            case PdfShadingType.LatticeFormGouraud:
            case PdfShadingType.CoonsPatchMesh:
            case PdfShadingType.TensorProductPatchMesh:
            {
                MeshColorResolver colorResolver = new(shading, palette, componentCount, functionSamples);
                mesh = BuildMeshVertices(shading, colorResolver, parameters.MaxTessellationVertices, observer);
                break;
            }
        }

        return new PdfShadingContent(shading.ShadingType, shading.BoundingBox, function, axial, radial, mesh);
    }
}
