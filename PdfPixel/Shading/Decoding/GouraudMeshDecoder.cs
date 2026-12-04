using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Streams;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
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
    /// Decodes all triangles from the shading stream, returning each as a MeshData (3 points, 3 colors).
    /// </summary>
    /// <returns>List of decoded MeshData instances.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public List<MeshData> Decode()
    {
        PdfObjectStream? stream = _shading.Stream;

        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        using PdfMemoryBlock memory = stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
        UintBitReader bitReader = new(memory.Memory.Span);

        if (_readFlag)
        {
            return ReadType4(ref bitReader);
        }
        else
        {
            return ReadType5(ref bitReader);
        }
    }


#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private List<MeshData> ReadType4(ref UintBitReader bitReader)
    {
        List<MeshData> patches = [];
        MeshData? previous = null;

        while (!bitReader.EndOfData)
        {
            var vertices = new PdfPoint[3];
            var values = new float[3 * _valueCount];
            MeshData meshData = new(vertices, values, bitReader.ReadBits(_bitsPerFlag));
            uint flag = meshData.Flag;

            if (flag == 0 || previous == null)
            {
                // Flag 0: read all three vertices/colors, ignore flags for vb and vc
                for (int i = 0; i < 3; i++)
                {
                    if (i > 0)
                    {
                        bitReader.ReadBits(_bitsPerFlag); // Ignore edge flag for vb and vc
                    }

                    vertices[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                    ReadVertexValues(ref bitReader, meshData.GetCorner(i, _valueCount));
                    // Skip padding bits for each vertex
                    bitReader.AlignToNextByte();
                }
            }
            else if (flag == 1)
            {
                // Flag 1: va and vb take the previous triangle's vb and vc, vc is read
                vertices[0] = previous.Points[1];
                vertices[1] = previous.Points[2];
                previous.GetCorner(1, _valueCount).CopyTo(meshData.GetCorner(0, _valueCount));
                previous.GetCorner(2, _valueCount).CopyTo(meshData.GetCorner(1, _valueCount));
                vertices[2] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                ReadVertexValues(ref bitReader, meshData.GetCorner(2, _valueCount));
                // Skip padding bits for the new vertex
                bitReader.AlignToNextByte();
            }
            else if (flag == 2)
            {
                // Flag 2: va takes the previous triangle's va and vb takes its vc, vc is read
                vertices[0] = previous.Points[0];
                vertices[1] = previous.Points[2];
                previous.GetCorner(0, _valueCount).CopyTo(meshData.GetCorner(0, _valueCount));
                previous.GetCorner(2, _valueCount).CopyTo(meshData.GetCorner(1, _valueCount));
                vertices[2] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
                ReadVertexValues(ref bitReader, meshData.GetCorner(2, _valueCount));
                // Skip padding bits for the new vertex
                bitReader.AlignToNextByte();
            }
            else
            {
                // Invalid flag value
                throw new InvalidOperationException($"Invalid Gouraud mesh triangle flag: {flag}");
            }

            patches.Add(meshData);
            previous = meshData;
        }

        return patches;
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private List<MeshData> ReadType5(ref UintBitReader bitReader)
    {
        List<PdfPoint> points = [];
        PdfValueList<float> values = new();
        var vertexValues = new float[_valueCount];

        while (!bitReader.EndOfData)
        {
            points.Add(MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale));
            ReadVertexValues(ref bitReader, vertexValues);

            bitReader.AlignToNextByte();

            foreach (float value in vertexValues)
            {
                values.Add(value);
            }
        }

        List<MeshData> patches = [];
        int rowCount = points.Count / _verticesPerRow;
        for (int rowIndex = 0; rowIndex < rowCount - 1; rowIndex++)
        {
            for (int columnIndex = 0; columnIndex < _verticesPerRow - 1; columnIndex++)
            {
                int idx0 = (rowIndex * _verticesPerRow) + columnIndex;
                int idx1 = idx0 + 1;
                int idx2 = idx0 + _verticesPerRow;
                int idx3 = idx2 + 1;

                patches.Add(CreateTriangle(points, values.Items, idx0, idx1, idx2));
                patches.Add(CreateTriangle(points, values.Items, idx1, idx3, idx2));
            }
        }

        return patches;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private MeshData CreateTriangle(List<PdfPoint> points, in ReadOnlySpan<float> values, int first, int second, int third)
    {
        MeshData triangle = new([points[first], points[second], points[third]], new float[3 * _valueCount], 0);
        values.Slice(first * _valueCount, _valueCount).CopyTo(triangle.GetCorner(0, _valueCount));
        values.Slice(second * _valueCount, _valueCount).CopyTo(triangle.GetCorner(1, _valueCount));
        values.Slice(third * _valueCount, _valueCount).CopyTo(triangle.GetCorner(2, _valueCount));

        return triangle;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertexValues(ref UintBitReader bitReader, in Span<float> destination)
        => MeshReader.ReadVertexValues(ref bitReader, _bitsPerComponent, _colorComponentMinAndScale, _decodedComponents, _colorResolver, destination);
}
