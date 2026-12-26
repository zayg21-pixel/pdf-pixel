using Microsoft.Extensions.Logging;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.PostScript;
using PdfPixel.PostScript.Compiler;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Functions;

/// <summary>
/// Represents a PDF PostScript Calculator function (Type 4).
/// </summary>
public sealed class PostScriptPdfFunction : PdfFunction
{
    private readonly PostScriptInstructionEvaluator _evaluator;
    private readonly float[] _clampedInput;

    /// <summary>
    /// Initializes the function <paramref name="evaluator"/> evaluates.
    /// </summary>
    /// <param name="domain">The input domain, one entry per input of <paramref name="evaluator"/>.</param>
    /// <param name="range">The output range, one entry per output of <paramref name="evaluator"/>.</param>
    /// <param name="evaluator">The compiled PostScript code.</param>
    public PostScriptPdfFunction(PdfRange[] domain, PdfRange[] range, PostScriptInstructionEvaluator evaluator)
        : base(
            (domain ?? throw new ArgumentNullException(nameof(domain))).Length,
            (range ?? throw new ArgumentNullException(nameof(range))).Length,
            domain,
            range)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _clampedInput = new float[domain.Length];
    }

    /// <inheritdoc />
    public override void Evaluate(ref float input, ref float output)
    {
        ref float clampedInput = ref MemoryMarshal.GetReference(_clampedInput.AsSpan());

        for (int inputIndex = 0; inputIndex < InputCount; inputIndex++)
        {
            Unsafe.Add(ref clampedInput, inputIndex) = Domain[inputIndex].Clamp(Unsafe.Add(ref input, inputIndex));
        }

        _evaluator.Evaluate(ref clampedInput, ref output);

        ClampOutput(ref output);
    }

    /// <summary>
    /// Creates a PostScriptPdfFunction from a PDF function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>PostScriptPdfFunction instance, or null if invalid.</returns>
    internal static PostScriptPdfFunction? FromObject(PdfObject functionObject)
    {
        if (functionObject == null)
        {
            return null;
        }

        PdfDictionary dictionary = functionObject.Dictionary;

        // Extract domain and range arrays
        float[]? domain = dictionary.GetArray(PdfTokens.DomainKey)?.GetFloatArray();
        float[]? range = dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();

        if (domain == null || domain.Length == 0)
        {
            return null;
        }

        if (range == null || range.Length == 0)
        {
            return null;
        }

        using PdfMemoryBlock streamBlock = functionObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
        if (streamBlock.Length == 0)
        {
            return null;
        }

        ILogger<PostScriptPdfFunction> logger = functionObject.Document.LoggerFactory.CreateLogger<PostScriptPdfFunction>();
        PdfRange[] domainRanges = PdfRange.FromArray(domain);
        PdfRange[] outputRanges = PdfRange.FromArray(range);
        PostScriptInstructionEvaluator? evaluator = PostScriptEvaluator.Compile(streamBlock.Span, domainRanges.Length, outputRanges.Length, logger);

        if (evaluator == null)
        {
            logger.LogWarning("PostScript function {Reference} is not valid; it is ignored.", functionObject.Reference);
            return null;
        }

        return new PostScriptPdfFunction(domainRanges, outputRanges, evaluator);
    }
}
