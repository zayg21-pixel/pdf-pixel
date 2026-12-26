using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Functions;

/// <summary>
/// Represents a PDF sampled function (Type 0) supporting N-dimensional input with multilinear interpolation.
/// </summary>
public sealed class SampledPdfFunction : PdfFunction
{
    private readonly int[] _sizes;
    private readonly int[] _strides;
    private readonly float[] _table;
    private readonly PdfRange[] _encodeRanges;
    private readonly int[] _lowerIndices;
    private readonly int[] _upperIndices;
    private readonly float[] _fractions;

    /// <summary>
    /// Initializes the function interpolating between the samples of <paramref name="table"/>.
    /// </summary>
    /// <param name="sizes">The number of samples in each input dimension, at least 1.</param>
    /// <param name="table">
    /// The output values of every sample, one after another, the first input dimension varying fastest.
    /// </param>
    /// <param name="encode">
    /// The sample positions the domain is mapped to, one entry per input, or <see langword="null"/> for all samples.
    /// </param>
    /// <param name="range">The output range, one entry per output value.</param>
    /// <param name="domain">The input domain, one entry per input.</param>
    public SampledPdfFunction(int[] sizes, float[] table, PdfRange[]? encode, PdfRange[] range, PdfRange[] domain)
        : base(
            (sizes ?? throw new ArgumentNullException(nameof(sizes))).Length,
            (range ?? throw new ArgumentNullException(nameof(range))).Length,
            domain ?? throw new ArgumentNullException(nameof(domain)),
            range)
    {
        int dimensions = sizes.Length;

        _sizes = sizes;
        _strides = BuildStrides(sizes);
        _table = table ?? throw new ArgumentNullException(nameof(table));

        _encodeRanges = BuildEncodeRanges(encode, sizes, dimensions);

        _lowerIndices = new int[dimensions];
        _upperIndices = new int[dimensions];
        _fractions = new float[dimensions];
    }

    private static int[] BuildStrides(int[] sizes)
    {
        var strides = new int[sizes.Length];
        int stride = 1;

        for (int dimensionIndex = 0; dimensionIndex < sizes.Length; dimensionIndex++)
        {
            strides[dimensionIndex] = stride;
            stride *= sizes[dimensionIndex];
        }

        return strides;
    }

    /// <summary>
    /// Builds one <see cref="PdfRange"/> per input dimension from the /Encode array, falling back to
    /// [0, size - 1] when unspecified.
    /// </summary>
    private static PdfRange[] BuildEncodeRanges(PdfRange[]? encode, int[] sizes, int dimensions)
    {
        if (encode != null && encode.Length >= dimensions)
        {
            return encode;
        }

        var ranges = new PdfRange[dimensions];
        for (int dimensionIndex = 0; dimensionIndex < dimensions; dimensionIndex++)
        {
            ranges[dimensionIndex] = new PdfRange(0f, sizes[dimensionIndex] - 1);
        }

        return ranges;
    }

    /// <summary>
    /// Creates a SampledPdfFunction from a PDF function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>SampledPdfFunction instance, or null if invalid.</returns>
    internal static SampledPdfFunction? FromObject(PdfObject functionObject)
    {
        if (functionObject == null)
        {
            return null;
        }

        PdfDictionary dictionary = functionObject.Dictionary;
        int[]? sizeSource = dictionary.GetArray(PdfTokens.SizeKey)?.GetIntegerArray();
        if (sizeSource == null || sizeSource.Length == 0)
        {
            return null;
        }

        int dimensions = sizeSource.Length;

        float[]? domain = dictionary.GetArray(PdfTokens.DomainKey)?.GetFloatArray();
        if (domain == null || domain.Length < 2 * dimensions)
        {
            return null;
        }

        var sizes = new int[dimensions];
        for (int dimensionIndex = 0; dimensionIndex < dimensions; dimensionIndex++)
        {
            sizes[dimensionIndex] = Math.Max(1, sizeSource[dimensionIndex]);
        }

        int bitsPerSample = dictionary.GetIntegerOrDefault(PdfTokens.BitsPerSampleKey);
        if (bitsPerSample < 1 || bitsPerSample > 32)
        {
            return null;
        }

        float[]? range = dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();
        if (range == null || range.Length < 2)
        {
            return null;
        }

        int componentCount = range.Length / 2;

        float[]? encode = dictionary.GetArray(PdfTokens.EncodeKey)?.GetFloatArray();
        float[]? decode = dictionary.GetArray(PdfTokens.DecodeKey)?.GetFloatArray();

        int totalSamples = 1;
        for (int dimensionIndex = 0; dimensionIndex < dimensions; dimensionIndex++)
        {
            long nextTotal = (long)totalSamples * sizes[dimensionIndex];
            if (nextTotal > 8_000_000)
            {
                return null;
            }

            totalSamples = (int)nextTotal;
        }

        long sampleBits = (long)totalSamples * componentCount * bitsPerSample;
        var sampleLength = (int)Math.Min((sampleBits + 7) / 8, int.MaxValue);
        using PdfMemoryBlock rawBlock = functionObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources, sampleLength);
        if (rawBlock.Length == 0)
        {
            return null;
        }

        PdfRange[] rangeEntries = PdfRange.FromArray(range);
        PdfRange[] outputRanges = (decode != null && decode.Length >= 2 * componentCount)
            ? PdfRange.FromArray(decode)
            : rangeEntries;

        UintBitReaderFixedLength bitReader = new(rawBlock.Span, bitsPerSample);
        var table = new float[totalSamples * componentCount];
        float factor = 1f / ((1UL << bitsPerSample) - 1);

        for (int linearIndex = 0; linearIndex < totalSamples; linearIndex++)
        {
            for (int componentIndex = 0; componentIndex < componentCount; componentIndex++)
            {
                uint sample = bitReader.Read();
                float normalized = sample * factor;
                table[(linearIndex * componentCount) + componentIndex] = outputRanges[componentIndex].Denormalize(normalized);
            }
        }

        PdfRange[]? encodeEntries = (encode != null) ? PdfRange.FromArray(encode) : null;

        return new SampledPdfFunction(sizes, table, encodeEntries, rangeEntries, PdfRange.FromArray(domain));
    }

    /// <summary>
    /// Gets the number of samples in each input dimension (sample grid sizes).
    /// </summary>
    public IReadOnlyList<int> Sizes => _sizes;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public override void Evaluate(ref float input, ref float output)
    {
        for (int dimensionIndex = 0; dimensionIndex < InputCount; dimensionIndex++)
        {
            int size = _sizes[dimensionIndex];
            PdfRange domainRange = Domain[dimensionIndex];
            // Clamp input to domain
            float inputValue = domainRange.Clamp(Unsafe.Add(ref input, dimensionIndex));

            float domainT = domainRange.Normalize(inputValue);
            float u = _encodeRanges[dimensionIndex].Denormalize(domainT);
            if (size == 1)
            {
                u = 0f;
            }

            if (u < 0f)
            {
                u = 0f;
            }
            else if (u > size - 1)
            {
                u = size - 1;
            }

            var lowerIndex = (int)Math.Floor(u);
            int upperIndex = lowerIndex + 1;
            if (upperIndex >= size)
            {
                upperIndex = lowerIndex;
            }

            float fraction = u - lowerIndex;

            _lowerIndices[dimensionIndex] = lowerIndex;
            _upperIndices[dimensionIndex] = upperIndex;
            _fractions[dimensionIndex] = fraction;
        }

        for (int componentIndex = 0; componentIndex < OutputCount; componentIndex++)
        {
            Unsafe.Add(ref output, componentIndex) = 0f;
        }

        int cornerCount = 1 << InputCount;
        for (int corner = 0; corner < cornerCount; corner++)
        {
            float weight = 1f;
            int linearIndex = 0;
            for (int dimensionIndex = 0; dimensionIndex < InputCount; dimensionIndex++)
            {
                bool useUpper = (corner & 1 << dimensionIndex) != 0;
                int sampleIndex = useUpper ? _upperIndices[dimensionIndex] : _lowerIndices[dimensionIndex];
                float f = _fractions[dimensionIndex];
                weight *= useUpper ? f : 1f - f;
                linearIndex += sampleIndex * _strides[dimensionIndex];
                if (weight == 0f)
                {
                    break;
                }
            }

            if (weight == 0f)
            {
                continue;
            }

            ref float samples = ref _table[linearIndex * OutputCount];
            for (int componentIndex = 0; componentIndex < OutputCount; componentIndex++)
            {
                Unsafe.Add(ref output, componentIndex) += weight * Unsafe.Add(ref samples, componentIndex);
            }
        }

        // Clamp output to range
        ClampOutput(ref output);
    }
}
