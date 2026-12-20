using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;

namespace PdfPixel.Shading;

/// <summary>
/// A shading decoded for drawing (ISO 32000-2 8.7.4.5): the color space its colors are given in, its color function,
/// its bounding box and whether its function is filtered, with the geometry of its type. Only the geometry matching
/// the shading's type is set; the rest stay null.
/// </summary>
public sealed class PdfShadingSource
{
    internal PdfShadingSource(
        PdfShadingType shadingType,
        PdfColorSpaceConverter colorSpace,
        PdfShadingFunction? function,
        PdfRectangle? boundingBox,
        bool antiAlias,
        PdfFunctionDomain? functionDomain,
        PdfAxialGradient? axial,
        PdfRadialGradient? radial,
        PdfTriangleMesh? triangles,
        PdfPatchMesh? patches)
    {
        ShadingType = shadingType;
        ColorSpace = colorSpace;
        Function = function;
        BoundingBox = boundingBox;
        AntiAlias = antiAlias;
        FunctionDomain = functionDomain;
        Axial = axial;
        Radial = radial;
        Triangles = triangles;
        Patches = patches;
        Bounds = GetBounds();
    }

    /// <summary>
    /// Gets the type of the shading.
    /// </summary>
    public PdfShadingType ShadingType { get; }

    /// <summary>
    /// Gets the color space the colors are given in: the base color space of an Indexed color space, whose palette
    /// <see cref="Function"/> or the mesh values already went through, otherwise the shading's color space.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the color function, or <see langword="null"/> for a mesh whose corners carry their colors.
    /// </summary>
    public PdfShadingFunction? Function { get; }

    /// <summary>
    /// Gets the bounding box (BBox) the shading is painted within, in shading space, or <see langword="null"/> when it
    /// declares none.
    /// </summary>
    public PdfRectangle? BoundingBox { get; }

    /// <summary>
    /// Gets whether the color function is filtered over each pixel (AntiAlias).
    /// </summary>
    public bool AntiAlias { get; }

    /// <summary>
    /// Gets the domain and matrix of a function-based (Type 1) shading.
    /// </summary>
    public PdfFunctionDomain? FunctionDomain { get; }

    /// <summary>
    /// Gets the geometry of an axial (Type 2) shading.
    /// </summary>
    public PdfAxialGradient? Axial { get; }

    /// <summary>
    /// Gets the geometry of a radial (Type 3) shading.
    /// </summary>
    public PdfRadialGradient? Radial { get; }

    /// <summary>
    /// Gets the triangles of a Gouraud-shaded triangle mesh (Type 4 and Type 5).
    /// </summary>
    public PdfTriangleMesh? Triangles { get; }

    /// <summary>
    /// Gets the patches of a patch mesh (Type 6 and Type 7).
    /// </summary>
    public PdfPatchMesh? Patches { get; }

    /// <summary>
    /// Gets the area the shading can paint in shading space, or <see langword="null"/> when it can paint everywhere it
    /// is drawn through.
    /// </summary>
    public PdfRectangle? Bounds { get; }

    private PdfRectangle? GetBounds()
    {
        PdfRectangle? bounds = BoundingBox;
        PdfRectangle? geometryBounds = GetGeometryBounds();

        if (geometryBounds != null)
        {
            bounds = (bounds != null) ? PdfRectangle.Intersect(bounds.Value, geometryBounds.Value) : geometryBounds;
        }

        return bounds;
    }

    private PdfRectangle? GetGeometryBounds()
    {
        if (FunctionDomain != null)
        {
            return FunctionDomain.Matrix.MapRect(FunctionDomain.Domain);
        }
        else if (Triangles != null)
        {
            return PdfRectangle.FromPoints(Triangles.Positions);
        }
        else if (Patches != null)
        {
            // A tensor-product patch lies within the convex hull of its control points.
            return PdfRectangle.FromPoints(Patches.ControlPoints);
        }
        else
        {
            return null;
        }
    }
}
