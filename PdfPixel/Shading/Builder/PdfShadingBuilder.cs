using PdfPixel.Color.ColorSpace;
using PdfPixel.Functions;
using PdfPixel.Shading.Decoding;

namespace PdfPixel.Shading.Builder;

/// <summary>
/// Decodes shading dictionaries into the shadings they define: function-based (type 1), axial (type 2), radial
/// (type 3), Gouraud (type 4/5), Coons (type 6) and tensor-product (type 7) shadings.
/// </summary>
internal static partial class PdfShadingBuilder
{
    /// <summary>
    /// Decodes the shading <paramref name="dictionary"/> defines: its color function and the geometry of its type, or
    /// null when it defines no geometry or its function does not give the components of its color space.
    /// </summary>
    /// <param name="dictionary">Entries of the shading dictionary.</param>
    /// <param name="observer">Execution observer for progress and cancellation.</param>
    public static PdfShading? Build(PdfShadingDictionary dictionary, IPdfExecutionObserver? observer)
    {
        PdfColorSpaceConverter colorSpace = dictionary.ColorSpace ?? PdfDeviceRgbColorSpaceConverter.Instance;
        PdfShadingFunction? function = null;

        if (dictionary.HasFunction)
        {
            int inputCount = (dictionary.ShadingType == PdfShadingType.FunctionBased) ? 2 : 1;

            foreach (PdfFunction componentFunction in dictionary.Functions)
            {
                if (componentFunction.InputCount != inputCount)
                {
                    return null;
                }
            }

            function = new PdfShadingFunction(dictionary.Functions);

            if (function.ComponentCount != colorSpace.Components)
            {
                return null;
            }
        }

        MeshColorResolver colorResolver = new(dictionary, colorSpace.Components);

        PdfShadingContent? content = null;

        switch (dictionary.ShadingType)
        {
            case PdfShadingType.FunctionBased:
            {
                content = BuildFunctionDomain(dictionary);
                break;
            }
            case PdfShadingType.Axial:
            {
                content = BuildAxialGradient(dictionary);
                break;
            }
            case PdfShadingType.Radial:
            {
                content = BuildRadialGradient(dictionary);
                break;
            }
            case PdfShadingType.FreeFormGouraud:
            case PdfShadingType.LatticeFormGouraud:
            {
                content = BuildTriangleMesh(dictionary, colorResolver, observer);
                break;
            }
            case PdfShadingType.CoonsPatchMesh:
            case PdfShadingType.TensorProductPatchMesh:
            {
                content = BuildPatchMesh(dictionary, colorResolver, observer);
                break;
            }
        }

        if (content == null)
        {
            return null;
        }

        return new PdfShading(
            dictionary.ShadingType,
            colorSpace,
            function,
            dictionary.Background,
            dictionary.BoundingBox,
            dictionary.AntiAlias,
            content);
    }
}
