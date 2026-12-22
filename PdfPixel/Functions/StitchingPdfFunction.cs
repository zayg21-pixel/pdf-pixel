using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Functions;

/// <summary>
/// Represents a PDF stitching function (Type 3) that delegates to sub-functions based on bounds and encoding.
/// </summary>
public sealed class StitchingPdfFunction : PdfFunction
{
    private readonly List<PdfFunction> _subFunctions;
    private readonly float[]? _bounds;
    private readonly PdfRange[] _segmentDomains;
    private readonly PdfRange[]? _segmentEncodes;

    private StitchingPdfFunction(List<PdfFunction> subFunctions, float[]? bounds, PdfRange[]? encode, PdfRange[] domain, PdfRange[]? range)
        : base(inputCount: 1, subFunctions[0].OutputCount, domain, range)
    {
        _subFunctions = subFunctions;
        _bounds = bounds;

        int segmentCount = subFunctions.Count;
        _segmentDomains = BuildSegmentDomains(domain[0], bounds, segmentCount);
        _segmentEncodes = (encode != null && encode.Length >= segmentCount) ? encode : null;
    }

    /// <summary>
    /// Builds one <see cref="PdfRange"/> per segment covering its [a, b) slice of <paramref name="domain"/>,
    /// using <paramref name="bounds"/> as the interior split points.
    /// </summary>
    private static PdfRange[] BuildSegmentDomains(in PdfRange domain, float[]? bounds, int segmentCount)
    {
        var segments = new PdfRange[segmentCount];
        for (int seg = 0; seg < segmentCount; seg++)
        {
            float lowerBound = domain.Min;
            if (seg > 0 && bounds != null && bounds.Length >= seg)
            {
                lowerBound = bounds[seg - 1];
            }

            float upperBound = domain.Max;
            if (bounds != null && bounds.Length > seg)
            {
                upperBound = bounds[seg];
            }

            segments[seg] = new PdfRange(lowerBound, upperBound);
        }

        return segments;
    }

    /// <summary>
    /// Creates a StitchingPdfFunction from a PDF function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>StitchingPdfFunction instance, or null if invalid.</returns>
    internal static StitchingPdfFunction? FromObject(PdfObject functionObject)
    {
        if (functionObject == null)
        {
            return null;
        }

        PdfDictionary dictionary = functionObject.Dictionary;
        PdfArray? subFunctionArray = dictionary.GetArray(PdfTokens.FunctionsKey);
        if (subFunctionArray == null || subFunctionArray.Count == 0)
        {
            return null;
        }

        List<PdfFunction> subFunctions = new(subFunctionArray.Count);
        for (int index = 0; index < subFunctionArray.Count; index++)
        {
            PdfFunction? subFunction = PdfFunctions.GetFunction(subFunctionArray, index);
            if (subFunction == null
                || subFunction.InputCount != 1
                || (index > 0 && subFunction.OutputCount != subFunctions[0].OutputCount))
            {
                ILogger logger = functionObject.Document.LoggerFactory.CreateLogger<StitchingPdfFunction>();
                logger.LogWarning("Function {Index} of stitching function {Reference} is not valid; the stitching function is ignored.", index, functionObject.Reference);
                return null;
            }

            subFunctions.Add(subFunction);
        }

        float[]? bounds = dictionary.GetArray(PdfTokens.BoundsKey)?.GetFloatArray();
        float[]? encode = dictionary.GetArray(PdfTokens.EncodeKey)?.GetFloatArray();
        float[]? domain = dictionary.GetArray(PdfTokens.DomainKey)?.GetFloatArray();
        float[]? range = dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();

        if (domain == null || domain.Length < 2)
        {
            domain = new float[] { 0f, 1f };
        }

        PdfRange[]? encodeEntries = (encode != null) ? PdfRange.FromArray(encode) : null;
        PdfRange[]? rangeEntries = (range != null) ? PdfRange.FromArray(range) : null;

        return new StitchingPdfFunction(subFunctions, bounds, encodeEntries, PdfRange.FromArray(domain), rangeEntries);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public override void Evaluate(ref float input, ref float output)
    {
        float x = Domain[0].Clamp(input);

        int segmentIndex = 0;
        if (_bounds?.Length > 0 && x > Domain[0].Min)
        {
            while (segmentIndex < _bounds.Length && x >= _bounds[segmentIndex])
            {
                segmentIndex++;
            }

            if (segmentIndex >= _subFunctions.Count)
            {
                segmentIndex = _subFunctions.Count - 1;
            }
        }

        float mappedInput = x;
        if (_bounds != null && _segmentEncodes != null)
        {
            float localT = _segmentDomains[segmentIndex].Normalize(x);
            mappedInput = _segmentEncodes[segmentIndex].Denormalize(localT);
        }

        _subFunctions[segmentIndex].Evaluate(ref mappedInput, ref output);
        ClampOutput(ref output);
    }
}
