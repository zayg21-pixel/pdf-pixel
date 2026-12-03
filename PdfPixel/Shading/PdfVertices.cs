using PdfPixel.Geometry;

namespace PdfPixel.Shading;

/// <summary>
/// A batch of tessellated triangles with per-vertex colors, produced by mesh shading decoding.
/// </summary>
public sealed class PdfVertices
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfVertices"/> class.
    /// </summary>
    /// <param name="positions">Vertex positions in shading space.</param>
    /// <param name="colors">
    /// Color components of every vertex, <paramref name="componentCount"/> per entry in <paramref name="positions"/>.
    /// </param>
    /// <param name="componentCount">Number of color components of each vertex.</param>
    /// <param name="indices">Triangle indices into <paramref name="positions"/>; null when vertices are already in triangle order.</param>
    public PdfVertices(PdfPoint[] positions, float[] colors, int componentCount, ushort[]? indices)
    {
        Positions = positions;
        Colors = colors;
        ComponentCount = componentCount;
        Indices = indices;
    }

    /// <summary>
    /// Gets the vertex positions in shading space.
    /// </summary>
    public PdfPoint[] Positions { get; }

    /// <summary>
    /// Gets the color components of every vertex, <see cref="ComponentCount"/> per entry in <see cref="Positions"/>, in
    /// the color space of the shading content.
    /// </summary>
    public float[] Colors { get; }

    /// <summary>
    /// Gets the number of color components of each vertex.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets the triangle indices into <see cref="Positions"/>; null when vertices are already in triangle order.
    /// </summary>
    public ushort[]? Indices { get; }
}
