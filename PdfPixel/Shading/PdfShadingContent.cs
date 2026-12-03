using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Shading.Builder;
using PdfPixel.Shading.Decoding;

namespace PdfPixel.Shading;

/// <summary>
/// Holds the rendering primitives built for one shading. Only the property matching the shading's
/// type is populated; the rest stay null.
/// </summary>
public sealed class PdfShadingContent
{
    private readonly PdfRectangle? _boundingBox;

    private PdfRectangle? _bounds;
    private bool _boundsCalculated;

    private PdfShadingContent(PdfShadingType shadingType, PdfRectangle? boundingBox)
    {
        ShadingType = shadingType;
        _boundingBox = boundingBox;
    }

    /// <summary>
    /// Type of the shading these primitives were built for.
    /// </summary>
    public PdfShadingType ShadingType { get; }

    /// <summary>
    /// Sampled image and matrix built for a function-based (Type 1) shading. Null unless this content
    /// holds a function-based shading.
    /// </summary>
    public PdfShadingImage? Function { get; private set; }

    /// <summary>
    /// Linear gradient built for an axial (Type 2) shading. Null unless this content holds an axial
    /// shading.
    /// </summary>
    public PdfAxialGradient? Axial { get; private set; }

    /// <summary>
    /// Radial gradient built for a radial (Type 3) shading. Null unless this content holds a radial
    /// shading.
    /// </summary>
    public PdfRadialGradient? Radial { get; private set; }

    /// <summary>
    /// Tessellated vertices built for a mesh shading: free-form or lattice-form Gouraud (Type 4 and
    /// Type 5), Coons or tensor-product patch mesh (Type 6 and Type 7). Null unless this content holds
    /// one of those shading types.
    /// </summary>
    public PdfVertices? Mesh { get; private set; }

    /// <summary>
    /// Returns the area these primitives paint in shading space, or null when they paint everywhere
    /// they are drawn through.
    /// </summary>
    public PdfRectangle? GetBounds()
    {
        if (!_boundsCalculated)
        {
            _bounds = CalculateBounds();
            _boundsCalculated = true;
        }

        return _bounds;
    }

    /// <summary>
    /// Returns the color space the colors of content built for <paramref name="colorSpace"/> are given in: the base
    /// color space of an Indexed color space, otherwise <paramref name="colorSpace"/>.
    /// </summary>
    /// <param name="colorSpace">Color space the shading specifies its colors in.</param>
    internal static PdfColorSpaceConverter GetColorSpace(PdfColorSpaceConverter colorSpace)
    {
        if (colorSpace is PdfIndexedColorSpaceConverter indexedColorSpace)
        {
            return indexedColorSpace.BaseColorSpace;
        }

        return colorSpace;
    }

    /// <summary>
    /// Builds the primitives for a shading, constructing the type-specific gradient, mesh, or image data.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="colorSpace">Color space the shading specifies its colors in.</param>
    /// <param name="state">Graphics state the shading is drawn from.</param>
    internal static PdfShadingContent Build(
        PdfShading shading,
        PdfColorSpaceConverter colorSpace,
        PdfGraphicsState state)
    {
        PdfShadingBuilder builder = new(state.Host.Document.LoggerFactory);
        int functionSamples = state.RenderingParameters.DefaultFunctionSamples;
        PdfPalette? palette = (colorSpace as PdfIndexedColorSpaceConverter)?.Palette;
        int componentCount = GetColorSpace(colorSpace).Components;

        PdfShadingContent content = new(shading.ShadingType, shading.BoundingBox);

        switch (shading.ShadingType)
        {
            case PdfShadingType.FunctionBased:
            {
                content.Function = builder.BuildFunctionBased(shading, palette, componentCount, functionSamples, state.ExecutionObserver);
                break;
            }
            case PdfShadingType.Axial:
            {
                PdfShadingColorStops? axialColorStops = builder.BuildShadingColorsAndStops(shading, palette, componentCount, functionSamples);
                if (axialColorStops != null)
                {
                    content.Axial = builder.BuildAxialGradient(shading, axialColorStops);
                }

                break;
            }
            case PdfShadingType.Radial:
            {
                PdfShadingColorStops? radialColorStops = builder.BuildShadingColorsAndStops(shading, palette, componentCount, functionSamples);
                if (radialColorStops != null)
                {
                    content.Radial = builder.BuildRadialGradient(shading, radialColorStops);
                }

                break;
            }
            case PdfShadingType.FreeFormGouraud:
            case PdfShadingType.LatticeFormGouraud:
            case PdfShadingType.CoonsPatchMesh:
            case PdfShadingType.TensorProductPatchMesh:
            {
                MeshColorResolver colorResolver = new(shading, palette, componentCount, functionSamples);
                content.Mesh = builder.BuildMeshVertices(
                    shading,
                    colorResolver,
                    state.RenderingParameters.MaxTessellationVertices,
                    state.ExecutionObserver);
                break;
            }
        }

        return content;
    }

    private PdfRectangle? CalculateBounds()
    {
        PdfRectangle? bounds = _boundingBox;
        PdfRectangle? primitiveBounds = GetPrimitiveBounds();

        if (primitiveBounds != null)
        {
            bounds = (bounds != null) ? PdfRectangle.Intersect(bounds.Value, primitiveBounds.Value) : primitiveBounds;
        }

        return bounds;
    }

    private PdfRectangle? GetPrimitiveBounds()
    {
        switch (ShadingType)
        {
            case PdfShadingType.FunctionBased:
            {
                if (Function == null)
                {
                    return null;
                }

                return Function.Matrix.MapRect(new PdfRectangle(0, 0, Function.Samples.Width, Function.Samples.Height));
            }
            case PdfShadingType.FreeFormGouraud:
            case PdfShadingType.LatticeFormGouraud:
            case PdfShadingType.CoonsPatchMesh:
            case PdfShadingType.TensorProductPatchMesh:
            {
                if (Mesh == null)
                {
                    return null;
                }

                return PdfRectangle.FromPoints(Mesh.Positions);
            }
            default:
            {
                return null;
            }
        }
    }
}
