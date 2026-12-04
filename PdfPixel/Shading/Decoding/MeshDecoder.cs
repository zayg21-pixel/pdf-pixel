using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Streams;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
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
    /// Decodes all mesh patches from the shading stream, returning normalized control points and corner colors.
    /// </summary>
    /// <returns>List of decoded <see cref="MeshData"/> instances.</returns>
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
        List<MeshData> patches = [];
        MeshData? previousPatch = null;

        while (!bitReader.EndOfData)
        {
            var rawFlag = (int)bitReader.ReadBits(_bitsPerFlag);
            var flag = (byte)(rawFlag & 0x3);

            if (rawFlag != flag)
            {
                throw new InvalidOperationException("Invalid flag for mesh parsing");
            }

            MeshData patch = DecodeMesh(ref bitReader, flag, previousPatch);
            patches.Add(patch);
            previousPatch = patch;
        }

        return patches;
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private MeshData DecodeMesh(ref UintBitReader bitReader, byte flag, MeshData? previousPatch)
    {
        var controlPoints = new PdfPoint[_controlPointCount];
        MeshData patch = new(controlPoints, new float[4 * _valueCount], flag);

        if (flag == 0)
        {
            for (int i = 0; i < _controlPointCount; i++)
            {
                controlPoints[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
            }

            for (int c = 0; c < 4; c++)
            {
                ReadVertexValues(ref bitReader, patch.GetCorner(c, _valueCount));
            }
        }
        else
        {
            if (previousPatch == null)
            {
                throw new InvalidDataException("Nonzero flag with no previous patch.");
            }

            for (int i = 4; i < _controlPointCount; i++)
            {
                controlPoints[i] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
            }

            ReadVertexValues(ref bitReader, patch.GetCorner(2, _valueCount));
            ReadVertexValues(ref bitReader, patch.GetCorner(3, _valueCount));
            switch (flag)
            {
                case 1:
                    {
                        controlPoints[0] = previousPatch.Points[3];
                        controlPoints[1] = previousPatch.Points[4];
                        controlPoints[2] = previousPatch.Points[5];
                        controlPoints[3] = previousPatch.Points[6];
                        previousPatch.GetCorner(1, _valueCount).CopyTo(patch.GetCorner(0, _valueCount));
                        previousPatch.GetCorner(2, _valueCount).CopyTo(patch.GetCorner(1, _valueCount));
                        break;
                    }
                case 2:
                    {
                        controlPoints[0] = previousPatch.Points[6];
                        controlPoints[1] = previousPatch.Points[7];
                        controlPoints[2] = previousPatch.Points[8];
                        controlPoints[3] = previousPatch.Points[9];
                        previousPatch.GetCorner(2, _valueCount).CopyTo(patch.GetCorner(0, _valueCount));
                        previousPatch.GetCorner(3, _valueCount).CopyTo(patch.GetCorner(1, _valueCount));
                        break;
                    }
                case 3:
                    {
                        controlPoints[0] = previousPatch.Points[9];
                        controlPoints[1] = previousPatch.Points[10];
                        controlPoints[2] = previousPatch.Points[11];
                        controlPoints[3] = previousPatch.Points[0];
                        previousPatch.GetCorner(3, _valueCount).CopyTo(patch.GetCorner(0, _valueCount));
                        previousPatch.GetCorner(0, _valueCount).CopyTo(patch.GetCorner(1, _valueCount));
                        break;
                    }
            }
        }

        // PDF spec: Each patch record must be padded to the next byte boundary.
        // If not byte-aligned, skip the remaining bits in the current byte.
        bitReader.AlignToNextByte();

        return patch;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ReadVertexValues(ref UintBitReader bitReader, in Span<float> destination)
        => MeshReader.ReadVertexValues(ref bitReader, _bitsPerComponent, _colorComponentMinAndScale, _decodedComponents, _colorResolver, destination);
}
