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
/// Subdivides the patches of a patch mesh into triangles for their size on the device.
/// </summary>
internal static class SnapPatchTessellator
{
    /// <summary>
    /// Returns the triangles the patches of <paramref name="mesh"/>, placed on the device by
    /// <paramref name="shadingToDevice"/>, are subdivided into: each patch into the grid of cells whose triangles stay
    /// within <see cref="PdfSnapGrid.FlatnessTolerance"/> of its tensor-product surface and whose colors stay within
    /// <see cref="PdfSnapGrid.SmoothnessTolerance"/> of the values interpolated bilinearly between its corners
    /// (ISO 32000-2 8.7.4.5.7 and 8.7.4.5.8); <paramref name="componentRanges"/> holds the range of each color
    /// component, null when each spans 0 to 1. The corner colors are looked up in <paramref name="palette"/> when the
    /// mesh gives them in an Indexed color space, <paramref name="componentRanges"/> then those of its base.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static SnapMeshVertices Tessellate(PdfPatchMesh mesh, in PdfMatrix shadingToDevice, PdfRange[]? componentRanges, PdfPalette? palette, PdfMemoryPool memoryPool)
    {
        int patchCount = mesh.PatchCount;
        int meshValueCount = mesh.ValueCount;
        int valueCount = meshValueCount;

        if (palette != null)
        {
            valueCount = palette.BaseColorSpace.Components;
        }

        using PdfMemoryBlock paletteCornersBlock = memoryPool.Rent(PdfPatchMesh.CornerCount * valueCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        Span<float> paletteCorners = MemoryMarshal.Cast<byte, float>(paletteCornersBlock.Span).Slice(0, PdfPatchMesh.CornerCount * valueCount);
        using PdfMemoryBlock gridsBlock = memoryPool.Rent(patchCount * Unsafe.SizeOf<SnapPatchGrid>(), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock tolerancesBlock = memoryPool.Rent(valueCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock surfacesBlock = memoryPool.Rent(patchCount * Unsafe.SizeOf<SnapPatchSurface>(), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock cornersBlock = memoryPool.Rent(patchCount * valueCount * Unsafe.SizeOf<Vector4>(), (int)PdfSnapMemoryCategory.Shadings);
        Span<SnapPatchGrid> grids = MemoryMarshal.Cast<byte, SnapPatchGrid>(gridsBlock.Span);
        Span<float> valueTolerances = MemoryMarshal.Cast<byte, float>(tolerancesBlock.Span);
        Span<SnapPatchSurface> surfaces = MemoryMarshal.Cast<byte, SnapPatchSurface>(surfacesBlock.Span);
        Span<Vector4> patchCorners = MemoryMarshal.Cast<byte, Vector4>(cornersBlock.Span);
        int vertexCount = 0;
        int triangleCount = 0;
        int longestRow = 0;

        SetValueTolerances(mesh, componentRanges, valueTolerances);

        for (int patch = 0; patch < patchCount; patch++)
        {
            ReadOnlySpan<PdfPoint> controlPoints = mesh.ControlPoints.AsSpan(patch * PdfPatchMesh.ControlPointCount, PdfPatchMesh.ControlPointCount);
            ReadOnlySpan<float> cornerValues = mesh.CornerValues.AsSpan(patch * PdfPatchMesh.CornerCount * meshValueCount, PdfPatchMesh.CornerCount * meshValueCount);

            if (palette != null)
            {
                SnapMeshPalette.LookUp(cornerValues, palette, paletteCorners);
                cornerValues = paletteCorners;
            }

            Span<Vector4> valueCorners = patchCorners.Slice(patch * valueCount, valueCount);
            surfaces[patch] = new SnapPatchSurface(controlPoints, shadingToDevice);
            SetValueCorners(cornerValues, valueCorners);
            SnapPatchGrid grid = SnapPatchGrid.Create(surfaces[patch], valueCorners, valueTolerances);
            grids[patch] = grid;
            vertexCount += (grid.USubdivisions + 1) * (grid.VSubdivisions + 1);
            triangleCount += 2 * grid.USubdivisions * grid.VSubdivisions;
            longestRow = Math.Max(longestRow, grid.VSubdivisions + 1);
        }

        PdfMemoryBlock positionsBlock = memoryPool.Rent(vertexCount * Unsafe.SizeOf<PdfPoint>(), (int)PdfSnapMemoryCategory.Shadings);
        PdfMemoryBlock valuesBlock = memoryPool.Rent(vertexCount * valueCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        PdfMemoryBlock indicesBlock = memoryPool.Rent(triangleCount * 3 * sizeof(int), (int)PdfSnapMemoryCategory.Shadings);
        using PdfMemoryBlock rowWeightsBlock = memoryPool.Rent(longestRow * 2 * Unsafe.SizeOf<Vector4>(), (int)PdfSnapMemoryCategory.Shadings);
        Span<PdfPoint> positions = MemoryMarshal.Cast<byte, PdfPoint>(positionsBlock.Span);
        Span<float> values = MemoryMarshal.Cast<byte, float>(valuesBlock.Span);
        Span<int> indices = MemoryMarshal.Cast<byte, int>(indicesBlock.Span);
        Span<Vector4> rowWeights = MemoryMarshal.Cast<byte, Vector4>(rowWeightsBlock.Span);
        int firstVertex = 0;
        int firstIndex = 0;

        for (int patch = 0; patch < patchCount; patch++)
        {
            SnapPatchGrid grid = grids[patch];
            int patchVertexCount = (grid.USubdivisions + 1) * (grid.VSubdivisions + 1);
            int patchIndexCount = 6 * grid.USubdivisions * grid.VSubdivisions;

            WriteVertices(
                surfaces[patch],
                grid,
                patchCorners.Slice(patch * valueCount, valueCount),
                rowWeights,
                positions.Slice(firstVertex, patchVertexCount),
                values.Slice(firstVertex * valueCount, patchVertexCount * valueCount));
            WriteIndices(grid, firstVertex, indices.Slice(firstIndex, patchIndexCount));
            firstVertex += patchVertexCount;
            firstIndex += patchIndexCount;
        }

        return new SnapMeshVertices(positionsBlock, meshValues: null, valuesBlock, indicesBlock, triangleCount, valueCount, mesh.ParameterRange);
    }

    /// <summary>
    /// Writes the positions and values of the vertices of a patch's grid, row by row along u.
    /// </summary>
    private static void WriteVertices(
        in SnapPatchSurface surface,
        in SnapPatchGrid grid,
        in ReadOnlySpan<Vector4> valueCorners,
        in Span<Vector4> rowWeights,
        in Span<PdfPoint> positions,
        in Span<float> values)
    {
        int valueCount = valueCorners.Length;
        int rowLength = grid.VSubdivisions + 1;
        Span<Vector4> bezierWeights = rowWeights.Slice(0, rowLength);
        Span<Vector4> vCornerWeights = rowWeights.Slice(rowLength, rowLength);

        SetRowWeights(grid.VSubdivisions, bezierWeights, vCornerWeights);

        for (int uIndex = 0; uIndex <= grid.USubdivisions; uIndex++)
        {
            float u = uIndex / (float)grid.USubdivisions;
            SnapCubicCurve curve = surface.GetCurveAt(SnapCubicCurve.GetWeights(u));
            Vector4 uCornerWeights = new(1 - u, 1 - u, u, u);
            int rowStart = uIndex * rowLength;

            for (int vIndex = 0; vIndex < rowLength; vIndex++)
            {
                int vertex = rowStart + vIndex;
                Vector4 cornerWeights = uCornerWeights * vCornerWeights[vIndex];
                Span<float> vertexValues = values.Slice(vertex * valueCount, valueCount);
                positions[vertex] = curve.Evaluate(bezierWeights[vIndex]);

                for (int value = 0; value < valueCount; value++)
                {
                    vertexValues[value] = Vector4.Dot(valueCorners[value], cornerWeights);
                }
            }
        }
    }

    /// <summary>
    /// Writes the two triangles of each cell of a patch's grid, whose vertices start at <paramref name="firstVertex"/>.
    /// </summary>
    private static void WriteIndices(in SnapPatchGrid grid, int firstVertex, in Span<int> indices)
    {
        int rowLength = grid.VSubdivisions + 1;
        int index = 0;

        for (int uIndex = 0; uIndex < grid.USubdivisions; uIndex++)
        {
            for (int vIndex = 0; vIndex < grid.VSubdivisions; vIndex++)
            {
                int vertex = firstVertex + (uIndex * rowLength) + vIndex;

                indices[index] = vertex;
                indices[index + 1] = vertex + rowLength;
                indices[index + 2] = vertex + 1;
                indices[index + 3] = vertex + rowLength;
                indices[index + 4] = vertex + rowLength + 1;
                indices[index + 5] = vertex + 1;
                index += 6;
            }
        }
    }

    /// <summary>
    /// Writes the largest error each vertex value may have: <see cref="PdfSnapGrid.SmoothnessTolerance"/> of the
    /// parameter's range, or of each color component's.
    /// </summary>
    private static void SetValueTolerances(PdfPatchMesh mesh, PdfRange[]? componentRanges, in Span<float> valueTolerances)
    {
        for (int value = 0; value < valueTolerances.Length; value++)
        {
            float range = 1;

            if (mesh.ParameterRange != null)
            {
                range = mesh.ParameterRange.Value.Range;
            }
            else if (componentRanges != null && value < componentRanges.Length)
            {
                range = componentRanges[value].Range;
            }

            valueTolerances[value] = PdfSnapGrid.SmoothnessTolerance * MathF.Abs(range);
        }
    }

    /// <summary>
    /// Writes, for each value, its four corners p00, p03, p33 and p30 as one vector, from the corner values stored
    /// corner by corner.
    /// </summary>
    private static void SetValueCorners(in ReadOnlySpan<float> cornerValues, in Span<Vector4> valueCorners)
    {
        int valueCount = valueCorners.Length;

        for (int value = 0; value < valueCount; value++)
        {
            valueCorners[value] = new Vector4(
                cornerValues[value],
                cornerValues[valueCount + value],
                cornerValues[(2 * valueCount) + value],
                cornerValues[(3 * valueCount) + value]);
        }
    }

    /// <summary>
    /// Writes the Bernstein weights and the corner weights along v of the vertices of a grid row of
    /// <paramref name="subdivisions"/> cells.
    /// </summary>
    private static void SetRowWeights(int subdivisions, in Span<Vector4> bezierWeights, in Span<Vector4> cornerWeights)
    {
        for (int vIndex = 0; vIndex < bezierWeights.Length; vIndex++)
        {
            float v = vIndex / (float)subdivisions;
            bezierWeights[vIndex] = SnapCubicCurve.GetWeights(v);
            cornerWeights[vIndex] = new Vector4(1 - v, v, v, 1 - v);
        }
    }
}
