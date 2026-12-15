using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;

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

    internal PdfShadingContent(
        PdfShadingType shadingType,
        PdfRectangle? boundingBox,
        PdfShadingImage? function,
        PdfAxialGradient? axial,
        PdfRadialGradient? radial,
        PdfVertices? mesh)
    {
        ShadingType = shadingType;
        _boundingBox = boundingBox;
        Function = function;
        Axial = axial;
        Radial = radial;
        Mesh = mesh;
    }

    /// <summary>
    /// Type of the shading these primitives were built for.
    /// </summary>
    public PdfShadingType ShadingType { get; }

    /// <summary>
    /// Sampled image and matrix built for a function-based (Type 1) shading. Null unless this content
    /// holds a function-based shading.
    /// </summary>
    public PdfShadingImage? Function { get; }

    /// <summary>
    /// Linear gradient built for an axial (Type 2) shading. Null unless this content holds an axial
    /// shading.
    /// </summary>
    public PdfAxialGradient? Axial { get; }

    /// <summary>
    /// Radial gradient built for a radial (Type 3) shading. Null unless this content holds a radial
    /// shading.
    /// </summary>
    public PdfRadialGradient? Radial { get; }

    /// <summary>
    /// Tessellated vertices built for a mesh shading: free-form or lattice-form Gouraud (Type 4 and
    /// Type 5), Coons or tensor-product patch mesh (Type 6 and Type 7). Null unless this content holds
    /// one of those shading types.
    /// </summary>
    public PdfVertices? Mesh { get; }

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
