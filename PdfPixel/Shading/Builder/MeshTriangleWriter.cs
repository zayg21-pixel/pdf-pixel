using PdfPixel.Geometry;
using PdfPixel.Shading.Decoding;
using System;

namespace PdfPixel.Shading.Builder;

/// <summary>
/// Writes the vertices of a Gouraud triangle mesh whose triangle count is known, one decoded triangle at a time:
/// subdivided when its colors come from a function, as the triangle itself otherwise.
/// </summary>
internal sealed class MeshTriangleWriter
{
    private readonly MeshColorResolver _colorResolver;
    private readonly PdfPoint[] _positions;
    private readonly float[] _colors;
    private readonly ushort[]? _indices;
    private readonly int _subdivisions;

    /// <summary>
    /// Initializes a writer of <paramref name="triangleCount"/> triangles with up to <paramref name="tessellation"/>
    /// subdivisions per edge.
    /// </summary>
    public MeshTriangleWriter(int triangleCount, int tessellation, MeshColorResolver colorResolver)
    {
        _colorResolver = colorResolver;

        if (colorResolver.IsParametric)
        {
            _subdivisions = MeshEvaluator.GetTriangleSubdivisions(tessellation, triangleCount);
            _positions = new PdfPoint[(_subdivisions + 1) * (_subdivisions + 2) / 2 * triangleCount];
            _indices = new ushort[_subdivisions * _subdivisions * 3 * triangleCount];
        }
        else
        {
            _positions = new PdfPoint[3 * triangleCount];
        }

        _colors = new float[_positions.Length * colorResolver.ComponentCount];
    }

    /// <summary>
    /// Writes triangle <paramref name="triangleIndex"/> from its three <paramref name="corners"/> and their
    /// <paramref name="cornerValues"/>, one corner after another.
    /// </summary>
    public void Write(int triangleIndex, PdfPoint[] corners, float[] cornerValues, IPdfExecutionObserver? observer)
    {
        if (_indices != null)
        {
            MeshEvaluator.TessellateTriangle(_positions, _colors, _indices, triangleIndex, _subdivisions, corners, cornerValues, _colorResolver, observer);
        }
        else
        {
            int componentCount = _colorResolver.ComponentCount;
            Array.Copy(corners, 0, _positions, triangleIndex * 3, 3);
            Array.Copy(cornerValues, 0, _colors, triangleIndex * 3 * componentCount, 3 * componentCount);
        }
    }

    /// <summary>
    /// Returns the vertices of every triangle written.
    /// </summary>
    public PdfVertices ToVertices() => new(_positions, _colors, _colorResolver.ComponentCount, _indices);
}
