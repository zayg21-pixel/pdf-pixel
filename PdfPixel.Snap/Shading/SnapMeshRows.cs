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
/// triangle claims the pixel centers it contains, a later triangle over an earlier one.
/// </summary>
internal sealed class SnapMeshRows : IDisposable
{
    private readonly PdfVertices _mesh;
    private readonly Memory<byte> _devicePositions;
    private readonly PdfIntegerRectangle _meshBounds;
    private readonly SnapColorConverter _converter;
    private readonly int _componentCount;
    private readonly PdfMemoryBlock _orderedTriangles;
    private readonly PdfMemoryBlock _rowEnds;
    private readonly PdfMemoryBlock _activeTriangles;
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
        _devicePositions = devicePositions;
        _meshBounds = meshBounds;
        _converter = converter;
        _componentCount = componentCount;
        _nextRow = meshBounds.Top;

        int triangleCount = (mesh.Indices != null) ? mesh.Indices.Length / 3 : mesh.Positions.Length / 3;
        int rowCount = meshBounds.Height;
        _orderedTriangles = memoryPool.Rent(triangleCount * Unsafe.SizeOf<SnapMeshTriangleRows>(), (int)PdfSnapMemoryCategory.Shadings);
        _activeTriangles = memoryPool.Rent(triangleCount * Unsafe.SizeOf<SnapMeshTriangleRows>(), (int)PdfSnapMemoryCategory.Shadings);
        _rowEnds = memoryPool.Rent(rowCount * sizeof(int), (int)PdfSnapMemoryCategory.Shadings);
        _colors = memoryPool.Rent(meshBounds.Width * componentCount * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);
        _shapes = memoryPool.Rent(meshBounds.Width * sizeof(float), (int)PdfSnapMemoryCategory.Shadings);

        // The active triangles' storage holds every triangle's rows, by mesh order, until they are sorted by first row.
        ref SnapMeshTriangleRows triangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_activeTriangles.Memory.Span));
        ref SnapMeshTriangleRows orderedTriangles = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, SnapMeshTriangleRows>(_orderedTriangles.Memory.Span));
        ref int rowEnds = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, int>(_rowEnds.Memory.Span));
        ref PdfPoint positions = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PdfPoint>(devicePositions.Span));
        MemoryMarshal.Cast<byte, int>(_rowEnds.Memory.Span).Clear();

        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            SnapMeshTriangleRows rows = GetTriangleRows(ref positions, triangle);
            Unsafe.Add(ref triangles, triangle) = rows;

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

        for (int triangle = 0; triangle < triangleCount; triangle++)
        {
            SnapMeshTriangleRows rows = Unsafe.Add(ref triangles, triangle);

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

        ref PdfPoint positions = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, PdfPoint>(_devicePositions.Span));
        PdfIntegerRectangle rowBounds = new(_meshBounds.Left, y, _meshBounds.Right, y + 1);

        for (int index = 0; index < _activeCount; index++)
        {
            ShadeTriangle(ref positions, Unsafe.Add(ref activeTriangles, index).Triangle, rowBounds);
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
    private SnapMeshTriangleRows GetTriangleRows(ref PdfPoint positions, int triangle)
    {
        PdfPoint point0 = Unsafe.Add(ref positions, GetVertex(triangle, 0));
        PdfPoint point1 = Unsafe.Add(ref positions, GetVertex(triangle, 1));
        PdfPoint point2 = Unsafe.Add(ref positions, GetVertex(triangle, 2));

        if (GetDoubleArea(point0, point1, point2) == 0)
        {
            return new SnapMeshTriangleRows(triangle, _meshBounds.Top, _meshBounds.Top);
        }

        float minX = Math.Min(point0.X, Math.Min(point1.X, point2.X));
        float minY = Math.Min(point0.Y, Math.Min(point1.Y, point2.Y));
        float maxX = Math.Max(point0.X, Math.Max(point1.X, point2.X));
        float maxY = Math.Max(point0.Y, Math.Max(point1.Y, point2.Y));
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(new PdfRectangle(minX, minY, maxX, maxY)), _meshBounds);

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return new SnapMeshTriangleRows(triangle, _meshBounds.Top, _meshBounds.Top);
        }

        return new SnapMeshTriangleRows(triangle, bounds.Top, bounds.Bottom);
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void ShadeTriangle(ref PdfPoint positions, int triangle, in PdfIntegerRectangle rowBounds)
    {
        int first = GetVertex(triangle, 0);
        int second = GetVertex(triangle, 1);
        int third = GetVertex(triangle, 2);
        PdfPoint point0 = Unsafe.Add(ref positions, first);
        PdfPoint point1 = Unsafe.Add(ref positions, second);
        PdfPoint point2 = Unsafe.Add(ref positions, third);

        SnapMeshTriangleSink sink = new(
            _converter,
            point0,
            point1,
            point2,
            _mesh.Colors,
            first * _mesh.ComponentCount,
            second * _mesh.ComponentCount,
            third * _mesh.ComponentCount,
            _mesh.ComponentCount,
            GetDoubleArea(point0, point1, point2),
            rowBounds,
            _componentCount,
            _colors.Memory,
            _shapes.Memory);

        SnapRasterizer.FillTriangle(point0, point1, point2, rowBounds, ref sink);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float GetDoubleArea(in PdfPoint point0, in PdfPoint point1, in PdfPoint point2)
        => ((point1.X - point0.X) * (point2.Y - point0.Y)) - ((point2.X - point0.X) * (point1.Y - point0.Y));

    /// <inheritdoc />
    public void Dispose()
    {
        _orderedTriangles.Dispose();
        _rowEnds.Dispose();
        _activeTriangles.Dispose();
        _colors.Dispose();
        _shapes.Dispose();
    }
}
