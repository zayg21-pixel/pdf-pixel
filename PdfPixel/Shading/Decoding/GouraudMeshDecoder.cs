using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Streams;
using PdfPixel.Text;
using System;
using System.IO;
using System.Runtime.CompilerServices;

namespace PdfPixel.Shading.Decoding;

/// <summary>
/// Provides decoding of PDF Gouraud-shaded triangle meshes (Type 4 and Type 5).
/// Extracts triangle vertices and their associated colors from the shading stream.
/// </summary>
internal sealed class GouraudMeshDecoder
{
    private readonly PdfShadingDictionary _shading;
    private readonly MeshColorResolver _colorResolver;
    private readonly int _bitsPerFlag;
    private readonly int _bitsPerCoordinate;
    private readonly int _bitsPerComponent;
    private readonly int _numColorComponents;
    private readonly bool _readFlag;
    private readonly float _xmin;
    private readonly float _ymin;
    private readonly float _xScale;
    private readonly float _yScale;
    private readonly ColorMinAndScale[] _colorComponentMinAndScale;
    private readonly float[] _decodedComponents;
    private readonly int _valueCount;
    private readonly int _verticesPerRow;

    public GouraudMeshDecoder(PdfShadingDictionary shading, MeshColorResolver colorResolver)
    {
        if (shading.ShadingType != PdfShadingType.FreeFormGouraud && shading.ShadingType != PdfShadingType.LatticeFormGouraud)
        {
            throw new ArgumentException($"Not supported shading type {shading.ShadingType}");
        }

        _shading = shading;
        _colorResolver = colorResolver;

        _bitsPerFlag = shading.BitsPerFlag ?? 0;
        _bitsPerCoordinate = shading.BitsPerCoordinate ?? 0;
        _bitsPerComponent = shading.BitsPerComponent ?? 0;
        PdfRange[]? decodeRanges = shading.Decode;
        if (decodeRanges == null || decodeRanges.Length < 3)
        {
            throw new ArgumentException("Decode array must contain at least xmin,xmax,ymin,ymax and pairs of min/max for each color component");
        }

        _numColorComponents = decodeRanges.Length - 2;
        PdfRange xRange = decodeRanges[0];
        PdfRange yRange = decodeRanges[1];
        _xmin = xRange.Min;
        _ymin = yRange.Min;
        float componentDenominator = 1f / ((1UL << _bitsPerComponent) - 1);
        float coordinateDenominator = 1f / ((1UL << _bitsPerCoordinate) - 1);
        _xScale = coordinateDenominator * xRange.Range;
        _yScale = coordinateDenominator * yRange.Range;

        _readFlag = shading.ShadingType == PdfShadingType.FreeFormGouraud;

        if (shading.ShadingType == PdfShadingType.LatticeFormGouraud)
        {
            _verticesPerRow = shading.VerticesPerRow ?? 0;
            if (_verticesPerRow < 2)
            {
                throw new ArgumentException("VerticesPerRow must be at least 2 for Type 5 shading.");
            }
        }

        // Precompute min and pre-multiplied scale for each color component
        _colorComponentMinAndScale = new ColorMinAndScale[_numColorComponents];
        for (int componentIndex = 0; componentIndex < _numColorComponents; componentIndex++)
        {
            PdfRange componentRange = decodeRanges[2 + componentIndex];
            float scalePremultiplied = componentDenominator * componentRange.Range;
            _colorComponentMinAndScale[componentIndex] = new ColorMinAndScale(componentRange.Min, scalePremultiplied);
        }

        _decodedComponents = new float[_numColorComponents];
        _valueCount = colorResolver.ValueCount;
    }

    /// <summary>
    /// Decodes the triangles from the shading stream.
    /// </summary>
    /// <returns>The triangles, or <see langword="null"/> when the stream holds none.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public PdfTriangleMesh? Decode(IPdfExecutionObserver? observer)
    {
        PdfObjectStream? stream = _shading.Stream;

        if (stream == null)
        {
            throw new InvalidDataException("Gouraud mesh shading has no stream.");
        }

        using PdfMemoryBlock memory = stream.DecodeAsMemory((int)PdfMemoryCategory.Resources, expectedLength: null, observer);
        int triangleCount;

        if (_readFlag)
        {
            triangleCount = CountType4Triangles(memory.Span);
        }
        else
        {
            triangleCount = CountType5Triangles(memory.Span);
        }

        if (triangleCount == 0)
        {
            return null;
        }

        var positions = new PdfPoint[3 * triangleCount];
        var values = new float[positions.Length * _valueCount];
        UintBitReader bitReader = new(memory.Span);

        if (_readFlag)
        {
            ReadType4(ref bitReader, triangleCount, positions, values, observer);
        }
        else
        {
            ReadType5(ref bitReader, triangleCount, positions, values, observer);
        }

        return new PdfTriangleMesh(positions, values, _valueCount, _colorResolver.ParameterRange);
    }

    /// <summary>
    /// Returns how many triangles the Type 4 records of <paramref name="data"/> hold: a triangle with flag 0, and the
    /// first, takes three vertex records, any other one.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private int CountType4Triangles(in ReadOnlySpan<byte> data)
    {
        int vertexBits = GetVertexBits();
        int vertexRecordBits = (_bitsPerFlag + vertexBits + 7) / 8 * 8;
        UintBitReader bitReader = new(data);
        int triangleCount = 0;

        while (!bitReader.EndOfData)
        {
            uint flag = bitReader.ReadBits(_bitsPerFlag);
            bitReader.Advance(1, vertexBits);
            bitReader.AlignToNextByte();

            if (flag == 0 || triangleCount == 0)
            {
                bitReader.Advance(2, vertexRecordBits);
            }
            else if (flag > 2)
            {
                throw new InvalidOperationException($"Invalid Gouraud mesh triangle flag: {flag}");
            }

            triangleCount++;
        }

        return triangleCount;
    }

    /// <summary>
    /// Returns how many triangles the Type 5 lattice of <paramref name="data"/> holds: two for each cell between two
    /// complete rows.
    /// </summary>
    private int CountType5Triangles(in ReadOnlySpan<byte> data)
    {
        int vertexRecordBytes = (GetVertexBits() + 7) / 8;
        int vertexCount = (data.Length + vertexRecordBytes - 1) / vertexRecordBytes;
        int rowCount = vertexCount / _verticesPerRow;

        if (rowCount < 2)
        {
            return 0;
        }
        else
        {
            return (rowCount - 1) * (_verticesPerRow - 1) * 2;
        }
    }

    private int GetVertexBits() => (2 * _bitsPerCoordinate) + (_numColorComponents * _bitsPerComponent);


#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void ReadType4(ref UintBitReader bitReader, int triangleCount, PdfPoint[] positions, float[] values, IPdfExecutionObserver? observer)
    {
        for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
        {
            uint flag = bitReader.ReadBits(_bitsPerFlag);
            int firstVertex = triangleIndex * 3;
            int previousVertex = firstVertex - 3;

            if (flag == 0 || triangleIndex == 0)
            {
                // Flag 0: read all three vertices, ignoring the flags of vb and vc.
                for (int corner = 0; corner < 3; corner++)
                {
                    if (corner > 0)
                    {
                        bitReader.ReadBits(_bitsPerFlag);
                    }

                    ReadVertex(ref bitReader, positions, values, firstVertex + corner);
                }
            }
            else if (flag == 1)
            {
                // Flag 1: va and vb take the previous triangle's vb and vc, vc is read.
                CopyVertex(positions, values, previousVertex + 1, firstVertex);
                CopyVertex(positions, values, previousVertex + 2, firstVertex + 1);
                ReadVertex(ref bitReader, positions, values, firstVertex + 2);
            }
            else if (flag == 2)
            {
                // Flag 2: va takes the previous triangle's va and vb takes its vc, vc is read.
                CopyVertex(positions, values, previousVertex, firstVertex);
                CopyVertex(positions, values, previousVertex + 2, firstVertex + 1);
                ReadVertex(ref bitReader, positions, values, firstVertex + 2);
            }
            else
            {
                throw new InvalidOperationException($"Invalid Gouraud mesh triangle flag: {flag}");
            }

            observer?.Notify();
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void ReadType5(ref UintBitReader bitReader, int triangleCount, PdfPoint[] positions, float[] values, IPdfExecutionObserver? observer)
    {
        var rowPoints = new PdfPoint[_verticesPerRow];
        var previousRowPoints = new PdfPoint[_verticesPerRow];
        var rowValues = new float[_verticesPerRow * _valueCount];
        var previousRowValues = new float[_verticesPerRow * _valueCount];
        int rowCount = (triangleCount / ((_verticesPerRow - 1) * 2)) + 1;
        int triangleIndex = 0;

        for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            for (int columnIndex = 0; columnIndex < _verticesPerRow; columnIndex++)
            {
                rowPoints[columnIndex] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                ReadVertexValues(ref bitReader, GetCorner(rowValues, columnIndex));
                bitReader.AlignToNextByte();
            }

            if (rowIndex > 0)
            {
                for (int columnIndex = 0; columnIndex < _verticesPerRow - 1; columnIndex++)
                {
                    int vertex = triangleIndex * 3;
                    SetVertex(positions, values, vertex, previousRowPoints, previousRowValues, columnIndex);
                    SetVertex(positions, values, vertex + 1, previousRowPoints, previousRowValues, columnIndex + 1);
                    SetVertex(positions, values, vertex + 2, rowPoints, rowValues, columnIndex);
                    SetVertex(positions, values, vertex + 3, previousRowPoints, previousRowValues, columnIndex + 1);
                    SetVertex(positions, values, vertex + 4, rowPoints, rowValues, columnIndex + 1);
                    SetVertex(positions, values, vertex + 5, rowPoints, rowValues, columnIndex);
                    triangleIndex += 2;
                }
            }

            observer?.Notify();

            PdfPoint[] decodedRowPoints = rowPoints;
            rowPoints = previousRowPoints;
            previousRowPoints = decodedRowPoints;

            float[] decodedRowValues = rowValues;
            rowValues = previousRowValues;
            previousRowValues = decodedRowValues;
        }
    }

    /// <summary>
    /// Reads a vertex record, after its flag, into vertex <paramref name="vertex"/> of the mesh.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertex(ref UintBitReader bitReader, PdfPoint[] positions, float[] values, int vertex)
    {
        positions[vertex] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
        ReadVertexValues(ref bitReader, GetCorner(values, vertex));
        bitReader.AlignToNextByte();
    }

    /// <summary>
    /// Sets vertex <paramref name="target"/> of the mesh to its vertex <paramref name="source"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CopyVertex(PdfPoint[] positions, float[] values, int source, int target)
    {
        positions[target] = positions[source];
        GetCorner(values, source).CopyTo(GetCorner(values, target));
    }

    /// <summary>
    /// Sets vertex <paramref name="vertex"/> of the mesh to the vertex in column <paramref name="column"/> of a lattice
    /// row.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetVertex(PdfPoint[] positions, float[] values, int vertex, PdfPoint[] rowPoints, float[] rowValues, int column)
    {
        positions[vertex] = rowPoints[column];
        GetCorner(rowValues, column).CopyTo(GetCorner(values, vertex));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<float> GetCorner(float[] values, int corner) => values.AsSpan(corner * _valueCount, _valueCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertexValues(ref UintBitReader bitReader, in Span<float> destination)
        => MeshReader.ReadVertexValues(ref bitReader, _bitsPerComponent, _colorComponentMinAndScale, _decodedComponents, _colorResolver, destination);
}
