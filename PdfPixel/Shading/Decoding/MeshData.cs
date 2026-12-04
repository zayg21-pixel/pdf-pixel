using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Shading.Decoding;

/// <summary>
/// Represents a decoded PDF mesh patch.
/// Handles Gouraud triangle meshes (Type 4/5), Coons (Type 6), and Tensor-Product (Type 7) mesh types.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="Points"/> property contains the patch's vertices or control points in user-space coordinates.
/// For Gouraud triangle meshes (Type 4/5), this will contain three vertices per triangle.
/// For Coons (Type 6) and Tensor-Product (Type 7) meshes, this will contain all control points for the patch.
/// The PDF decode array has already been applied; these points are not normalized.
/// </para>
/// <para>
/// The <see cref="CornerValues"/> property contains the color values of the patch corners, one after another.
/// For Gouraud triangle meshes, this will contain three corners (one per vertex).
/// For Coons and Tensor-Product meshes, this will contain four corners.
/// </para>
/// <para>
/// The <see cref="Flag"/> property contains the edge flag for the patch, as decoded from the shading stream.
/// For Gouraud triangle meshes, this is the edge flag for the triangle's first vertex.
/// For Coons and Tensor-Product meshes, this may be unused.
/// </para>
/// </remarks>
internal class MeshData
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MeshData"/> class.
    /// </summary>
    /// <param name="points">Vertices or control points in user-space coordinates (decode applied).</param>
    /// <param name="cornerValues">Color values of the patch corners or triangle vertices, one corner after another.</param>
    /// <param name="flag">Edge flag for the patch, as decoded from the shading stream.</param>
    internal MeshData(PdfPoint[] points, float[] cornerValues, uint flag)
    {
        Points = points;
        CornerValues = cornerValues;
        Flag = flag;
    }

    /// <summary>
    /// Gets the vertices or control points for the patch in user-space coordinates.
    /// The PDF decode array has already been applied; these are not normalized.
    /// </summary>
    public PdfPoint[] Points { get; }

    /// <summary>
    /// Gets the color values of the patch corners or triangle vertices, one corner after another.
    /// </summary>
    public float[] CornerValues { get; }

    /// <summary>
    /// Gets the edge flag for the patch, as decoded from the shading stream.
    /// </summary>
    public uint Flag { get; }

    /// <summary>
    /// Returns the <paramref name="valueCount"/> values of corner <paramref name="corner"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<float> GetCorner(int corner, int valueCount) => CornerValues.AsSpan(corner * valueCount, valueCount);
}
