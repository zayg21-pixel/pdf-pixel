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
/// Provides decoding of PDF mesh shading patches, extracting normalized control points and corner colors.
/// Supports both Coons patch mesh (Type 6) and Tensor-product patch mesh (Type 7).
/// </summary>
internal sealed class MeshDecoder
{
    private const int CoonsTermCount = 8;
    private const int SharedEdgePointCount = 4;
    private const int BoundaryPointCount = 12;

    // Matrix index 4·i + j of each control point p_ij, in the order the stream gives them: p00 p01 p02 p03 p13 p23 p33
    // p32 p31 p30 p20 p10, then for Type 7 p11 p12 p22 p21 (ISO 32000-2 8.7.4.5.7 and 8.7.4.5.8).
    private static readonly int[] StreamOrder = [0, 1, 2, 3, 7, 11, 15, 14, 13, 12, 8, 4, 5, 6, 10, 9];

    // Matrix index of each internal point of a Coons patch (p11, p12, p21, p22), then of the boundary points its
    // formula weighs by CoonsWeights (ISO 32000-2 8.7.4.5.8).
    private static readonly int[] CoonsTerms =
    [
        5, 0, 1, 4, 3, 12, 13, 7, 15,
        6, 3, 2, 7, 0, 15, 14, 4, 12,
        9, 12, 13, 8, 15, 0, 1, 11, 3,
        10, 15, 14, 11, 12, 3, 2, 8, 0
    ];

    private static readonly float[] CoonsWeights = [-4, 6, 6, -2, -2, 3, 3, -1];

    private readonly PdfShadingDictionary _shading;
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

    public MeshDecoder(PdfShadingDictionary shading, MeshColorResolver colorResolver)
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
    /// Decodes the mesh patches from the shading stream, each as a tensor-product patch.
    /// </summary>
    /// <returns>The patches, or <see langword="null"/> when the stream holds none.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public PdfPatchMesh? Decode(IPdfExecutionObserver? observer)
    {
        PdfObjectStream? stream = _shading.Stream;

        if (stream == null)
        {
            throw new InvalidDataException("Patch mesh shading has no stream.");
        }

        using PdfMemoryBlock memory = stream.DecodeAsMemory((int)PdfMemoryCategory.Resources, expectedLength: null, observer);
        int patchCount = CountPatches(memory.Span);

        if (patchCount == 0)
        {
            return null;
        }

        var controlPoints = new PdfPoint[patchCount * PdfPatchMesh.ControlPointCount];
        var cornerValues = new float[patchCount * PdfPatchMesh.CornerCount * _valueCount];
        UintBitReader bitReader = new(memory.Span);

        for (int patchIndex = 0; patchIndex < patchCount; patchIndex++)
        {
            byte flag = ReadFlag(ref bitReader);

            if (flag != 0 && patchIndex == 0)
            {
                throw new InvalidDataException("Nonzero flag with no previous patch.");
            }

            DecodePatch(ref bitReader, flag, controlPoints, cornerValues, patchIndex);

            if (_controlPointCount < PdfPatchMesh.ControlPointCount)
            {
                SetCoonsInternalPoints(controlPoints, patchIndex * PdfPatchMesh.ControlPointCount);
            }

            observer?.Notify();
        }

        return new PdfPatchMesh(controlPoints, cornerValues, _valueCount, _colorResolver.ParameterRange);
    }

    /// <summary>
    /// Sets the internal control points p11, p12, p21 and p22 of a Coons patch from its boundary curves (ISO 32000-2
    /// 8.7.4.5.8).
    /// </summary>
    private static void SetCoonsInternalPoints(PdfPoint[] controlPoints, int firstPoint)
    {
        for (int pointIndex = 0; pointIndex < CoonsTerms.Length; pointIndex += CoonsTermCount + 1)
        {
            float x = 0;
            float y = 0;

            for (int term = 0; term < CoonsTermCount; term++)
            {
                PdfPoint point = controlPoints[firstPoint + CoonsTerms[pointIndex + 1 + term]];
                x += CoonsWeights[term] * point.X;
                y += CoonsWeights[term] * point.Y;
            }

            controlPoints[firstPoint + CoonsTerms[pointIndex]] = new PdfPoint(x / 9, y / 9);
        }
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
    /// Decodes the record of patch <paramref name="patchIndex"/>, after its flag, into its control points, by matrix
    /// index, and its corner values; with a nonzero flag, the edge it shares comes from the previous patch (ISO 32000-2
    /// 8.7.4.5.7).
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void DecodePatch(ref UintBitReader bitReader, byte flag, PdfPoint[] controlPoints, float[] cornerValues, int patchIndex)
    {
        int firstPoint = patchIndex * PdfPatchMesh.ControlPointCount;
        int firstCorner = patchIndex * PdfPatchMesh.CornerCount;
        int firstReadPoint = 0;
        int firstReadCorner = 0;

        if (flag != 0)
        {
            // The shared edge starts at stream point 3·flag of the previous patch, and its first corner at corner flag.
            int previousPoint = firstPoint - PdfPatchMesh.ControlPointCount;
            int previousCorner = firstCorner - PdfPatchMesh.CornerCount;

            for (int streamIndex = 0; streamIndex < SharedEdgePointCount; streamIndex++)
            {
                int previousStreamIndex = (((SharedEdgePointCount - 1) * flag) + streamIndex) % BoundaryPointCount;
                controlPoints[firstPoint + StreamOrder[streamIndex]] = controlPoints[previousPoint + StreamOrder[previousStreamIndex]];
            }

            GetCorner(cornerValues, previousCorner + flag).CopyTo(GetCorner(cornerValues, firstCorner));
            GetCorner(cornerValues, previousCorner + ((flag + 1) % PdfPatchMesh.CornerCount)).CopyTo(GetCorner(cornerValues, firstCorner + 1));
            firstReadPoint = SharedEdgePointCount;
            firstReadCorner = 2;
        }

        for (int streamIndex = firstReadPoint; streamIndex < _controlPointCount; streamIndex++)
        {
            controlPoints[firstPoint + StreamOrder[streamIndex]] = MeshReader.ReadPoint(ref bitReader, _bitsPerCoordinate, _xmin, _ymin, _xScale, _yScale);
        }

        for (int corner = firstReadCorner; corner < PdfPatchMesh.CornerCount; corner++)
        {
            ReadVertexValues(ref bitReader, GetCorner(cornerValues, firstCorner + corner));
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
