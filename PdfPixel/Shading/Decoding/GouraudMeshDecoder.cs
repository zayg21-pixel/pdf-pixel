using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Shading.Builder;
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
internal class GouraudMeshDecoder
{
    private readonly PdfShading _shading;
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

    public GouraudMeshDecoder(PdfShading shading, MeshColorResolver colorResolver)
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
    /// Decodes the triangles from the shading stream and writes each as it is read into vertices for all of them, with
    /// up to <paramref name="tessellation"/> subdivisions per triangle edge.
    /// </summary>
    /// <returns>The vertices of every triangle, or <see langword="null"/> when the stream holds none.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public PdfVertices? Decode(int tessellation, IPdfExecutionObserver? observer)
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
            triangleCount = CountType4Triangles(memory.Memory.Span);
        }
        else
        {
            triangleCount = CountType5Triangles(memory.Memory.Span);
        }

        if (triangleCount == 0)
        {
            return null;
        }

        MeshTriangleWriter writer = new(triangleCount, tessellation, _colorResolver);
        UintBitReader bitReader = new(memory.Memory.Span);

        if (_readFlag)
        {
            ReadType4(ref bitReader, triangleCount, writer, observer);
        }
        else
        {
            ReadType5(ref bitReader, triangleCount, writer, observer);
        }

        return writer.ToVertices();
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
    private void ReadType4(ref UintBitReader bitReader, int triangleCount, MeshTriangleWriter writer, IPdfExecutionObserver? observer)
    {
        var corners = new PdfPoint[3];
        var previousCorners = new PdfPoint[3];
        var cornerValues = new float[3 * _valueCount];
        var previousCornerValues = new float[3 * _valueCount];

        for (int triangleIndex = 0; triangleIndex < triangleCount; triangleIndex++)
        {
            uint flag = bitReader.ReadBits(_bitsPerFlag);

            if (flag == 0 || triangleIndex == 0)
            {
                // Flag 0: read all three vertices/colors, ignore flags for vb and vc
                for (int i = 0; i < 3; i++)
                {
                    if (i > 0)
                    {
                        bitReader.ReadBits(_bitsPerFlag); // Ignore edge flag for vb and vc
                    }

                    corners[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                    ReadVertexValues(ref bitReader, GetCorner(cornerValues, i));
                    // Skip padding bits for each vertex
                    bitReader.AlignToNextByte();
                }
            }
            else if (flag == 1)
            {
                // Flag 1: va and vb take the previous triangle's vb and vc, vc is read
                corners[0] = previousCorners[1];
                corners[1] = previousCorners[2];
                GetCorner(previousCornerValues, 1).CopyTo(GetCorner(cornerValues, 0));
                GetCorner(previousCornerValues, 2).CopyTo(GetCorner(cornerValues, 1));
                corners[2] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                ReadVertexValues(ref bitReader, GetCorner(cornerValues, 2));
                // Skip padding bits for the new vertex
                bitReader.AlignToNextByte();
            }
            else if (flag == 2)
            {
                // Flag 2: va takes the previous triangle's va and vb takes its vc, vc is read
                corners[0] = previousCorners[0];
                corners[1] = previousCorners[2];
                GetCorner(previousCornerValues, 0).CopyTo(GetCorner(cornerValues, 0));
                GetCorner(previousCornerValues, 2).CopyTo(GetCorner(cornerValues, 1));
                corners[2] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                ReadVertexValues(ref bitReader, GetCorner(cornerValues, 2));
                // Skip padding bits for the new vertex
                bitReader.AlignToNextByte();
            }
            else
            {
                // Invalid flag value
                throw new InvalidOperationException($"Invalid Gouraud mesh triangle flag: {flag}");
            }

            writer.Write(triangleIndex, corners, cornerValues, observer);

            PdfPoint[] decodedCorners = corners;
            corners = previousCorners;
            previousCorners = decodedCorners;

            float[] decodedCornerValues = cornerValues;
            cornerValues = previousCornerValues;
            previousCornerValues = decodedCornerValues;
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void ReadType5(ref UintBitReader bitReader, int triangleCount, MeshTriangleWriter writer, IPdfExecutionObserver? observer)
    {
        var rowPoints = new PdfPoint[_verticesPerRow];
        var previousRowPoints = new PdfPoint[_verticesPerRow];
        var rowValues = new float[_verticesPerRow * _valueCount];
        var previousRowValues = new float[_verticesPerRow * _valueCount];
        var corners = new PdfPoint[3];
        var cornerValues = new float[3 * _valueCount];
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
                    SetCorner(corners, cornerValues, 0, previousRowPoints, previousRowValues, columnIndex);
                    SetCorner(corners, cornerValues, 1, previousRowPoints, previousRowValues, columnIndex + 1);
                    SetCorner(corners, cornerValues, 2, rowPoints, rowValues, columnIndex);
                    writer.Write(triangleIndex, corners, cornerValues, observer);
                    triangleIndex++;

                    SetCorner(corners, cornerValues, 0, previousRowPoints, previousRowValues, columnIndex + 1);
                    SetCorner(corners, cornerValues, 1, rowPoints, rowValues, columnIndex + 1);
                    SetCorner(corners, cornerValues, 2, rowPoints, rowValues, columnIndex);
                    writer.Write(triangleIndex, corners, cornerValues, observer);
                    triangleIndex++;
                }
            }

            PdfPoint[] decodedRowPoints = rowPoints;
            rowPoints = previousRowPoints;
            previousRowPoints = decodedRowPoints;

            float[] decodedRowValues = rowValues;
            rowValues = previousRowValues;
            previousRowValues = decodedRowValues;
        }
    }

    /// <summary>
    /// Sets corner <paramref name="corner"/> of a triangle to the vertex in column <paramref name="column"/> of a lattice
    /// row.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetCorner(PdfPoint[] corners, float[] cornerValues, int corner, PdfPoint[] rowPoints, float[] rowValues, int column)
    {
        corners[corner] = rowPoints[column];
        GetCorner(rowValues, column).CopyTo(GetCorner(cornerValues, corner));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<float> GetCorner(float[] values, int corner) => values.AsSpan(corner * _valueCount, _valueCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertexValues(ref UintBitReader bitReader, in Span<float> destination)
        => MeshReader.ReadVertexValues(ref bitReader, _bitsPerComponent, _colorComponentMinAndScale, _decodedComponents, _colorResolver, destination);
}
