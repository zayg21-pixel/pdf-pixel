using PdfPixel.Shading.Decoding;

namespace PdfPixel.Shading.Builder;

internal static partial class PdfShadingBuilder
{
    /// <summary>
    /// Decodes the triangles of a Gouraud-shaded triangle mesh (Type 4 and Type 5), or null when its stream holds none.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="colorResolver">Resolver of the vertex values.</param>
    /// <param name="observer">Execution observer for long-running operations.</param>
    public static PdfTriangleMesh? BuildTriangleMesh(PdfShadingDictionary shading, MeshColorResolver colorResolver, IPdfExecutionObserver? observer)
    {
        GouraudMeshDecoder decoder = new(shading, colorResolver);

        return decoder.Decode(observer);
    }

    /// <summary>
    /// Decodes the patches of a Coons or tensor-product patch mesh (Type 6 and Type 7), or null when its stream holds
    /// none.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="colorResolver">Resolver of the corner values.</param>
    /// <param name="observer">Execution observer for long-running operations.</param>
    public static PdfPatchMesh? BuildPatchMesh(PdfShadingDictionary shading, MeshColorResolver colorResolver, IPdfExecutionObserver? observer)
    {
        MeshDecoder decoder = new(shading, colorResolver);

        return decoder.Decode(observer);
    }
}
