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
/// Provides decoding of PDF mesh shading patches, extracting normalized control points and corner colors.
/// Supports both Coons patch mesh (Type 6) and Tensor-product patch mesh (Type 7).
/// </summary>
internal class MeshDecoder
{
    private readonly PdfShading _shading;
    private readonly MeshColorResolver _colorResolver;
    private readonly int _bitsPerFlag;
    private readonly int _bitsPerCoordinate;
    private readonly int _bitsPerComponent;
    private readonly int _numColorComponents;
    private readonly int _controlPointCount;
    private readonly float _componentDenominator;
    private readonly float _coordinateDenominator;
    private readonly float _xmin;
    private readonly float _ymin;
    private readonly float _xScale;
    private readonly float _yScale;
    private readonly ColorMinAndScale[] _colorComponentMinAndScale;
    private readonly float[] _decodedComponents;
    private readonly int _valueCount;

    public MeshDecoder(PdfShading shading, MeshColorResolver colorResolver)
    {
        if (shading.ShadingType != PdfShadingType.CoonsPatchMesh &&  shading.ShadingType != PdfShadingType.TensorProductPatchMesh)
        {
            throw new ArgumentException($"Not supported shading type {shading.ShadingType}");
        }

        _shading = shading;
        _colorResolver = colorResolver;

        _bitsPerCoordinate = shading.BitsPerCoordinate ?? 0;
        _bitsPerComponent = shading.BitsPerComponent ?? 0;
        _bitsPerFlag = shading.BitsPerFlag ?? 0;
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
        _controlPointCount = (shading.ShadingType == PdfShadingType.TensorProductPatchMesh) ? 16 : 12;
        _componentDenominator = 1f / ((1UL << _bitsPerComponent) - 1);
        _coordinateDenominator = 1f / ((1UL << _bitsPerCoordinate) - 1);
        _xScale = _coordinateDenominator * xRange.Range;
        _yScale = _coordinateDenominator * yRange.Range;

        // Precompute min and pre-multiplied scale for each color component
        _colorComponentMinAndScale = new ColorMinAndScale[_numColorComponents];
        for (int componentIndex = 0; componentIndex < _numColorComponents; componentIndex++)
        {
            PdfRange componentRange = decodeRanges[2 + componentIndex];
            float scalePremultiplied = _componentDenominator * componentRange.Range;
            _colorComponentMinAndScale[componentIndex] = new ColorMinAndScale(componentRange.Min, scalePremultiplied);
        }

        _decodedComponents = new float[_numColorComponents];
        _valueCount = colorResolver.ValueCount;
    }

    /// <summary>
    /// Decodes the mesh patches from the shading stream and tessellates each as it is read into vertices for all of
    /// them, with up to <paramref name="tessellation"/> subdivisions per patch axis.
    /// </summary>
    /// <returns>The vertices of every patch, or <see langword="null"/> when the stream holds none.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public PdfVertices? Decode(int tessellation, IPdfExecutionObserver? observer)
    {
        PdfObjectStream? stream = _shading.Stream;

        if (stream == null)
        {
            throw new InvalidDataException("Patch mesh shading has no stream.");
        }

        using PdfMemoryBlock memory = stream.DecodeAsMemory((int)PdfMemoryCategory.Resources, expectedLength: null, observer);
        int patchCount = CountPatches(memory.Memory.Span);

        if (patchCount == 0)
        {
            return null;
        }

        int patchTessellation = MeshEvaluator.GetPatchTessellation(tessellation, patchCount);
        int vertexCountPerAxis = patchTessellation + 1;
        int componentCount = _colorResolver.ComponentCount;
        var positions = new PdfPoint[patchCount * vertexCountPerAxis * vertexCountPerAxis];
        var colors = new float[positions.Length * componentCount];
        var indices = new ushort[patchCount * patchTessellation * patchTessellation * 6];
        var points = new PdfPoint[_controlPointCount];
        var previousPoints = new PdfPoint[_controlPointCount];
        var cornerValues = new float[4 * _valueCount];
        var previousCornerValues = new float[4 * _valueCount];
        UintBitReader bitReader = new(memory.Memory.Span);

        for (int patchIndex = 0; patchIndex < patchCount; patchIndex++)
        {
            byte flag = ReadFlag(ref bitReader);

            if (flag != 0 && patchIndex == 0)
            {
                throw new InvalidDataException("Nonzero flag with no previous patch.");
            }

            DecodePatch(ref bitReader, flag, points, cornerValues, previousPoints, previousCornerValues);
            MeshEvaluator.TessellatePatch(positions, colors, indices, patchIndex, patchTessellation, points, cornerValues, _colorResolver, observer);

            PdfPoint[] decodedPoints = points;
            points = previousPoints;
            previousPoints = decodedPoints;

            float[] decodedCornerValues = cornerValues;
            cornerValues = previousCornerValues;
            previousCornerValues = decodedCornerValues;
        }

        return new PdfVertices(positions, colors, componentCount, indices);
    }

    /// <summary>
    /// Returns how many patch records <paramref name="data"/> holds, from the size each flag gives its record.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private int CountPatches(in ReadOnlySpan<byte> data)
    {
        int pointBits = 2 * _bitsPerCoordinate;
        int cornerBits = _numColorComponents * _bitsPerComponent;
        int fullPatchBits = (_controlPointCount * pointBits) + (4 * cornerBits);
        int continuedPatchBits = ((_controlPointCount - 4) * pointBits) + (2 * cornerBits);
        UintBitReader bitReader = new(data);
        int patchCount = 0;

        while (!bitReader.EndOfData)
        {
            if (ReadFlag(ref bitReader) == 0)
            {
                bitReader.Advance(1, fullPatchBits);
            }
            else
            {
                bitReader.Advance(1, continuedPatchBits);
            }

            bitReader.AlignToNextByte();
            patchCount++;
        }

        return patchCount;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadFlag(ref UintBitReader bitReader)
    {
        var rawFlag = (int)bitReader.ReadBits(_bitsPerFlag);
        var flag = (byte)(rawFlag & 0x3);

        if (rawFlag != flag)
        {
            throw new InvalidOperationException("Invalid flag for mesh parsing");
        }

        return flag;
    }

    /// <summary>
    /// Decodes the patch record after its flag into <paramref name="points"/> and <paramref name="cornerValues"/>, taking
    /// the edge it shares from the previous patch's <paramref name="previousPoints"/> and
    /// <paramref name="previousCornerValues"/>.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void DecodePatch(
        ref UintBitReader bitReader,
        byte flag,
        PdfPoint[] points,
        float[] cornerValues,
        PdfPoint[] previousPoints,
        float[] previousCornerValues)
    {
        if (flag == 0)
        {
            for (int i = 0; i < _controlPointCount; i++)
            {
                points[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
            }

            for (int c = 0; c < 4; c++)
            {
                ReadVertexValues(ref bitReader, GetCorner(cornerValues, c));
            }
        }
        else
        {
            for (int i = 4; i < _controlPointCount; i++)
            {
                points[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
            }

            ReadVertexValues(ref bitReader, GetCorner(cornerValues, 2));
            ReadVertexValues(ref bitReader, GetCorner(cornerValues, 3));
            switch (flag)
            {
                case 1:
                    {
                        points[0] = previousPoints[3];
                        points[1] = previousPoints[4];
                        points[2] = previousPoints[5];
                        points[3] = previousPoints[6];
                        GetCorner(previousCornerValues, 1).CopyTo(GetCorner(cornerValues, 0));
                        GetCorner(previousCornerValues, 2).CopyTo(GetCorner(cornerValues, 1));
                        break;
                    }
                case 2:
                    {
                        points[0] = previousPoints[6];
                        points[1] = previousPoints[7];
                        points[2] = previousPoints[8];
                        points[3] = previousPoints[9];
                        GetCorner(previousCornerValues, 2).CopyTo(GetCorner(cornerValues, 0));
                        GetCorner(previousCornerValues, 3).CopyTo(GetCorner(cornerValues, 1));
                        break;
                    }
                case 3:
                    {
                        points[0] = previousPoints[9];
                        points[1] = previousPoints[10];
                        points[2] = previousPoints[11];
                        points[3] = previousPoints[0];
                        GetCorner(previousCornerValues, 3).CopyTo(GetCorner(cornerValues, 0));
                        GetCorner(previousCornerValues, 0).CopyTo(GetCorner(cornerValues, 1));
                        break;
                    }
            }
        }

        // PDF spec: Each patch record must be padded to the next byte boundary.
        // If not byte-aligned, skip the remaining bits in the current byte.
        bitReader.AlignToNextByte();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<float> GetCorner(float[] cornerValues, int corner) => cornerValues.AsSpan(corner * _valueCount, _valueCount);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertexValues(ref UintBitReader bitReader, in Span<float> destination)
        => MeshReader.ReadVertexValues(ref bitReader, _bitsPerComponent, _colorComponentMinAndScale, _decodedComponents, _colorResolver, destination);
}
