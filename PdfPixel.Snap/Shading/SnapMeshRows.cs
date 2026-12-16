using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Shading;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The colors and shapes a mesh's triangles give one row of the mesh bounds at a time, rows taken top to bottom: each
/// triangle claims the pixels it touches, a later triangle over an earlier one.
/// </summary>
internal sealed class SnapMeshRows : IDisposable
{
    private readonly PdfVertices _mesh;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly SnapColorConverter _converter;
    private readonly int _componentCount;
    private readonly PdfMemoryBlock _triangles;
    private readonly PdfMemoryBlock _orderedTriangles;
    private readonly PdfMemoryBlock _rowEnds;
    private readonly PdfMemoryBlock _activeTriangles;
    private readonly PdfMemoryBlock _components;
    private readonly PdfMemoryBlock _colors;
    private readonly PdfMemoryBlock _shapes;
    private int _nextRow;
    private int _activeCount;

    /// <summary>
    /// Initializes the rows of <paramref name="mesh"/> within <paramref name="meshBounds"/>, its positions mapped to
    /// device space in <paramref name="devicePositions"/>, with buffers rented from <paramref name="memoryPool"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public SnapMeshRows(
        PdfVertices mesh,
        in Memory<byte> devicePositions,
        in PdfIntegerRectangle meshBounds,
        SnapColorConverter converter,
        int componentCount,
        PdfMemoryPool memoryPool)
    {
        _mesh = mesh;
        _meshBounds = meshBounds;
        _converter = converter;
        _componentCount = componentCount;
        _nextRow = meshBounds.Top;

        int triangleCount = (mesh.Indices != null) ? mesh.Indices.Length / 3 : mesh.Positions.Length / 3;
        int rowCount = meshBounds.Height;
        _triangles = memoryPool.Rent(triangleCount * Unsafe.SizeOf<SnapTriangle>(), (int)PdfSnapMemoryCategory.Shadings);
        _orderedTriangles = memoryPool.Rent(triangleCount * Unsafe.SizeOf<SnapMeshTriangleRows>(), (int)PdfSnapMemoryCategory.Shadings);
        _activeTriangles = memoryPool.Rent(triangleCount * Unsafe.SizeOf<SnapMeshTriangleRows>(), (int)PdfSnapMemoryCategory.Shadings);
        _rowEnds = memoryPool.Rent(rowCount * sizeof(int), (int)PdfSnapMemoryCategory.Shadings);
        _components = memoryPool.Rent(meshBounds.Width * mesh.ComponentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        _colors = memoryPool.Rent(meshBounds.Width * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        _shapes = memoryPool.Rent(meshBounds.Width * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

        // The active triangles' storage holds every triangle's rows, by mesh order, until they are sorted by first row.
        ref SnapMeshTriangleRows triangleRows = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_activeTriangles.Memory.Span));
        ref SnapMeshTriangleRows orderedTriangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_orderedTriangles.Memory.Span));
        ref int rowEnds = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(_rowEnds.Memory.Span));
        ref SnapTriangle triangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapTriangle>(_triangles.Memory.Span));
        ref PdfPoint positions = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PdfPoint>(devicePositions.Span));
        MemoryMarshal.Cast<byte, int>(_rowEnds.Memory.Span).Clear();

        for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
        {
            ref SnapTriangle triangle = ref Unsafe.Add(ref triangles, triangleIndex);
            triangle = new SnapTriangle(
                Unsafe.Add(ref positions, GetVertex(triangleIndex, 0)),
                Unsafe.Add(ref positions, GetVertex(triangleIndex, 1)),
                Unsafe.Add(ref positions, GetVertex(triangleIndex, 2)));

            SnapMeshTriangleRows rows = GetTriangleRows(triangle, triangleIndex);
            Unsafe.Add(ref triangleRows, triangleIndex) = rows;

            if (rows.Top < rows.Bottom)
            {
                Unsafe.Add(ref rowEnds, rows.Top - meshBounds.Top)++;
            }
        }

        int rowStart = 0;

        for (int row = 0; row < rowCount; row++)
        {
            int rowTriangleCount = Unsafe.Add(ref rowEnds, row);
            Unsafe.Add(ref rowEnds, row) = rowStart;
            rowStart += rowTriangleCount;
        }

        for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
        {
            SnapMeshTriangleRows rows = Unsafe.Add(ref triangleRows, triangleIndex);

            if (rows.Top < rows.Bottom)
            {
                ref int rowEnd = ref Unsafe.Add(ref rowEnds, rows.Top - meshBounds.Top);
                Unsafe.Add(ref orderedTriangles, rowEnd) = rows;
                rowEnd++;
            }
        }
    }

    /// <summary>
    /// Gets the colors of the current row from column <paramref name="left"/>, one color for each of
    /// <paramref name="count"/> pixels.
    /// </summary>
    public ReadOnlySpan<float> GetColors(int left, int count)
        => MemoryMarshal.Cast<byte, float>(_colors.Memory.Span).Slice((left - _meshBounds.Left) * _componentCount, count * _componentCount);

    /// <summary>
    /// Gets the shapes of the current row from column <paramref name="left"/>, 1 where a triangle claims the pixel and 0
    /// elsewhere.
    /// </summary>
    public ReadOnlySpan<float> GetShapes(int left, int count)
        => MemoryMarshal.Cast<byte, float>(_shapes.Memory.Span).Slice(left - _meshBounds.Left, count);

    /// <summary>
    /// Makes row <paramref name="y"/> the current row; rows are taken top to bottom, each once or more in a row.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void MoveToRow(int y)
    {
        if (y < _nextRow)
        {
            return;
        }

        ref SnapMeshTriangleRows orderedTriangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_orderedTriangles.Memory.Span));
        ref SnapMeshTriangleRows activeTriangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_activeTriangles.Memory.Span));
        ref int rowEnds = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(_rowEnds.Memory.Span));
        int rowStart = (_nextRow == _meshBounds.Top) ? 0 : Unsafe.Add(ref rowEnds, _nextRow - _meshBounds.Top - 1);

        for (int row = _nextRow; row <= y; row++)
        {
            int rowEnd = Unsafe.Add(ref rowEnds, row - _meshBounds.Top);
            MergeActive(ref activeTriangles, ref Unsafe.Add(ref orderedTriangles, rowStart), rowEnd - rowStart);
            rowStart = rowEnd;
        }

        _nextRow = y + 1;

        int keptCount = 0;

        for (int index = 0; index < _activeCount; index++)
        {
            SnapMeshTriangleRows rows = Unsafe.Add(ref activeTriangles, index);

            if (rows.Bottom > y)
            {
                Unsafe.Add(ref activeTriangles, keptCount) = rows;
                keptCount++;
            }
        }

        _activeCount = keptCount;
        _colors.Memory.Span.Clear();
        _shapes.Memory.Span.Clear();

        ref SnapTriangle triangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapTriangle>(_triangles.Memory.Span));
        PdfIntegerRectangle rowBounds = new(_meshBounds.Left, y, _meshBounds.Right, y + 1);

        for (int index = 0; index < _activeCount; index++)
        {
            int triangleIndex = Unsafe.Add(ref activeTriangles, index).Triangle;
            ShadeTriangle(Unsafe.Add(ref triangles, triangleIndex), triangleIndex, rowBounds);
        }
    }

    /// <summary>
    /// Merges <paramref name="count"/> triangles in mesh order into the active triangles, which stay in mesh order.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void MergeActive(ref SnapMeshTriangleRows activeTriangles, ref SnapMeshTriangleRows newTriangles, int count)
    {
        int activeIndex = _activeCount - 1;
        int newIndex = count - 1;
        int target = _activeCount + count - 1;

        while (newIndex >= 0)
        {
            if (activeIndex >= 0 && Unsafe.Add(ref activeTriangles, activeIndex).Triangle > Unsafe.Add(ref newTriangles, newIndex).Triangle)
            {
                Unsafe.Add(ref activeTriangles, target) = Unsafe.Add(ref activeTriangles, activeIndex);
                activeIndex--;
            }
            else
            {
                Unsafe.Add(ref activeTriangles, target) = Unsafe.Add(ref newTriangles, newIndex);
                newIndex--;
            }

            target--;
        }

        _activeCount += count;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetVertex(int triangle, int corner)
    {
        int index = (triangle * 3) + corner;

        if (_mesh.Indices != null)
        {
            return _mesh.Indices[index];
        }
        else
        {
            return index;
        }
    }

    /// <summary>
    /// Returns the rows within the mesh bounds in which the triangle may claim pixels, none when it claims none.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private SnapMeshTriangleRows GetTriangleRows(in SnapTriangle triangle, int triangleIndex)
    {
        PdfIntegerRectangle? touchedPixels = triangle.TouchedPixels;
        SnapMeshTriangleRows rows = new(triangleIndex, _meshBounds.Top, _meshBounds.Top);

        if (touchedPixels != null)
        {
            PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(touchedPixels.Value, _meshBounds);

            if (bounds.Width > 0 && bounds.Height > 0)
            {
                rows = new SnapMeshTriangleRows(triangleIndex, bounds.Top, bounds.Bottom);
            }
        }

        return rows;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void ShadeTriangle(in SnapTriangle triangle, int triangleIndex, in PdfIntegerRectangle rowBounds)
    {
        SnapMeshTriangleSink sink = new(
            _converter,
            triangle,
            _mesh.Colors,
            GetVertex(triangleIndex, 0) * _mesh.ComponentCount,
            GetVertex(triangleIndex, 1) * _mesh.ComponentCount,
            GetVertex(triangleIndex, 2) * _mesh.ComponentCount,
            _mesh.ComponentCount,
            rowBounds,
            _componentCount,
            _components.Memory,
            _colors.Memory,
            _shapes.Memory);

        SnapRasterizer.FillTriangle(triangle, rowBounds, ref sink);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _triangles.Dispose();
        _orderedTriangles.Dispose();
        _rowEnds.Dispose();
        _activeTriangles.Dispose();
        _components.Dispose();
        _colors.Dispose();
        _shapes.Dispose();
    }
}
