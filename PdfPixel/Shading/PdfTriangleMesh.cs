using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Shading;

/// <summary>
/// The triangles of a free-form or lattice-form Gouraud-shaded triangle mesh (Type 4 and Type 5, ISO 32000-2 8.7.4.5.5
/// and 8.7.4.5.6), in the order they are painted.
/// </summary>
public sealed class PdfTriangleMesh : PdfShadingContent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfTriangleMesh"/> class.
    /// </summary>
    /// <param name="positions">The corners of every triangle, three per triangle, in shading space.</param>
    /// <param name="values">
    /// The values of every corner, <paramref name="valueCount"/> per entry in <paramref name="positions"/>.
    /// </param>
    /// <param name="valueCount">
    /// The number of values of each corner: 1, the function input t, when the shading has a function, otherwise its
    /// color components.
    /// </param>
    /// <param name="parameterRange">
    /// The range of the function input t (Decode), or <see langword="null"/> when the shading has no function.
    /// </param>
    public PdfTriangleMesh(PdfPoint[] positions, float[] values, int valueCount, PdfRange? parameterRange)
        : base(PdfRectangle.FromPoints(positions))
    {
        Positions = positions;
        Values = values;
        ValueCount = valueCount;
        ParameterRange = parameterRange;
    }

    /// <summary>
    /// Gets the corners of every triangle, three per triangle, in shading space.
    /// </summary>
    public PdfPoint[] Positions { get; }

    /// <summary>
    /// Gets the values of every corner, <see cref="ValueCount"/> per entry in <see cref="Positions"/>.
    /// </summary>
    public float[] Values { get; }

    /// <summary>
    /// Gets the number of values of each corner: 1, the function input t, when the shading has a function, otherwise
    /// its color components.
    /// </summary>
    public int ValueCount { get; }

    /// <summary>
    /// Gets the range of the function input t (Decode), or <see langword="null"/> when the shading has no function.
    /// </summary>
    public PdfRange? ParameterRange { get; }
}
