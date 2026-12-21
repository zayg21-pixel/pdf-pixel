using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Shading;
using PdfPixel.Snap.Rasterization;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The triangles of a mesh shading on the device, in the order they are painted, with the values of their corners: a
/// triangle mesh's own, or the triangles a patch mesh is subdivided into for the device size of each patch.
/// </summary>
internal sealed class SnapMeshVertices : IDisposable
{
    private readonly PdfMemoryBlock _positions;
    private readonly float[]? _meshValues;
    private readonly PdfMemoryBlock? _patchValues;
    private readonly PdfMemoryBlock? _indices;

    /// <summary>
    /// Creates the vertices of a mesh: <paramref name="meshValues"/> a triangle mesh's own vertex values,
    /// <paramref name="patchValues"/> the values rented for the triangles a patch mesh is subdivided into, with their
    /// <paramref name="indices"/>, or for the colors a triangle mesh's indices select.
    /// </summary>
    public SnapMeshVertices(
        in PdfMemoryBlock positions,
        float[]? meshValues,
        PdfMemoryBlock? patchValues,
        PdfMemoryBlock? indices,
        int triangleCount,
        int valueCount,
        PdfRange? parameterRange)
    {
        _positions = positions;
        _meshValues = meshValues;
        _patchValues = patchValues;
        _indices = indices;
        TriangleCount = triangleCount;
        ValueCount = valueCount;
        ParameterRange = parameterRange;
    }

    /// <summary>
    /// Gets the number of triangles.
    /// </summary>
    public int TriangleCount { get; }

    /// <summary>
    /// Gets the number of values of each vertex: 1, the function input t, when the shading has a function, otherwise
    /// its color components.
    /// </summary>
    public int ValueCount { get; }

    /// <summary>
    /// Gets the range of the function input t, or <see langword="null"/> when vertices carry color components.
    /// </summary>
    public PdfRange? ParameterRange { get; }

    /// <summary>
    /// Gets the device position of every vertex.
    /// </summary>
    public ReadOnlySpan<PdfPoint> Positions => MemoryMarshal.Cast<byte, PdfPoint>(_positions.Span);

    /// <summary>
    /// Gets the values of every vertex, <see cref="ValueCount"/> per vertex.
    /// </summary>
    public ReadOnlySpan<float> Values
    {
        get
        {
            if (_meshValues != null)
            {
                return _meshValues;
            }
            else
            {
                return MemoryMarshal.Cast<byte, float>(_patchValues.GetValueOrDefault().Span);
            }
        }
    }

    /// <summary>
    /// Returns the vertex at corner <paramref name="corner"/> of triangle <paramref name="triangle"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetVertex(int triangle, int corner)
    {
        int index = (triangle * 3) + corner;

        if (_indices != null)
        {
            return MemoryMarshal.Cast<byte, int>(_indices.Value.Span)[index];
        }
        else
        {
            return index;
        }
    }

    /// <summary>
    /// Returns the device bounds of every vertex, or <see langword="null"/> when there is none.
    /// </summary>
    public PdfRectangle? GetBounds()
    {
        ReadOnlySpan<PdfPoint> positions = Positions;

        if (positions.IsEmpty)
        {
            return null;
        }

        float minimumX = float.MaxValue;
        float minimumY = float.MaxValue;
        float maximumX = float.MinValue;
        float maximumY = float.MinValue;

        foreach (PdfPoint position in positions)
        {
            minimumX = Math.Min(minimumX, position.X);
            minimumY = Math.Min(minimumY, position.Y);
            maximumX = Math.Max(maximumX, position.X);
            maximumY = Math.Max(maximumY, position.Y);
        }

        return new PdfRectangle(minimumX, minimumY, maximumX, maximumY);
    }

    /// <summary>
    /// Returns how many device pixels the whole parameter range runs across in the triangle where t changes slowest per
    /// pixel, 0 when t is constant in every triangle.
    /// </summary>
    public float GetParameterDeviceLength()
    {
        float rangeLength = Math.Abs(ParameterRange.GetValueOrDefault().Range);
        float deviceLength = 0;

        for (int triangle = 0; triangle < TriangleCount; triangle++)
        {
            float footprint = GetParameterFootprint(triangle);

            if (footprint > 0)
            {
                deviceLength = Math.Max(deviceLength, rangeLength / footprint);
            }
        }

        return deviceLength;
    }

    /// <summary>
    /// Returns how much t changes across one pixel of triangle <paramref name="triangle"/>: along each device axis
    /// summed, 0 when the triangle has no area.
    /// </summary>
    public float GetParameterFootprint(int triangle)
    {
        ReadOnlySpan<PdfPoint> positions = Positions;
        ReadOnlySpan<float> values = Values;
        int vertex0 = GetVertex(triangle, 0);
        int vertex1 = GetVertex(triangle, 1);
        int vertex2 = GetVertex(triangle, 2);
        PdfPoint point0 = positions[vertex0];
        PdfPoint point1 = positions[vertex1];
        PdfPoint point2 = positions[vertex2];
        float delta1 = values[vertex1 * ValueCount] - values[vertex0 * ValueCount];
        float delta2 = values[vertex2 * ValueCount] - values[vertex0 * ValueCount];
        float doubleArea = ((point1.X - point0.X) * (point2.Y - point0.Y)) - ((point2.X - point0.X) * (point1.Y - point0.Y));

        if (doubleArea == 0 || float.IsNaN(doubleArea) || float.IsInfinity(doubleArea))
        {
            return 0;
        }

        float gradientX = ((delta1 * (point2.Y - point0.Y)) - (delta2 * (point1.Y - point0.Y))) / doubleArea;
        float gradientY = ((delta2 * (point1.X - point0.X)) - (delta1 * (point2.X - point0.X))) / doubleArea;

        return Math.Abs(gradientX) + Math.Abs(gradientY);
    }

    /// <summary>
    /// Returns the triangles of <paramref name="mesh"/> placed on the device by <paramref name="shadingToDevice"/>, their
    /// colors looked up in <paramref name="palette"/> when the mesh gives them in an Indexed color space.
    /// </summary>
    public static SnapMeshVertices FromTriangles(PdfTriangleMesh mesh, in PdfMatrix shadingToDevice, PdfPalette? palette, PdfMemoryPool memoryPool)
    {
        int vertexCount = mesh.Positions.Length;
        PdfMemoryBlock positionsBlock = memoryPool.Rent(vertexCount * Unsafe.SizeOf<PdfPoint>(), (int)PdfSnapMemoryCategory.Shadings);
        Span<PdfPoint> positions = MemoryMarshal.Cast<byte, PdfPoint>(positionsBlock.Span);

        for (int vertex = 0; vertex < vertexCount; vertex++)
        {
            positions[vertex] = shadingToDevice.MapPoint(mesh.Positions[vertex]);
        }

        if (palette == null)
        {
            return new SnapMeshVertices(positionsBlock, mesh.Values, patchValues: null, indices: null, vertexCount / 3, mesh.ValueCount, mesh.ParameterRange);
        }
        else
        {
            int componentCount = palette.BaseColorSpace.Components;
            PdfMemoryBlock valuesBlock = memoryPool.Rent(vertexCount * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
            SnapMeshPalette.LookUp(mesh.Values.AsSpan(0, vertexCount), palette, MemoryMarshal.Cast<byte, float>(valuesBlock.Span));

            return new SnapMeshVertices(positionsBlock, meshValues: null, valuesBlock, indices: null, vertexCount / 3, componentCount, mesh.ParameterRange);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _positions.Dispose();
        _patchValues?.Dispose();
        _indices?.Dispose();
    }
}
