using Microsoft.Extensions.Logging;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.PostScript;
using PdfPixel.PostScript.Compiler;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Functions;

/// <summary>
/// Represents a PDF PostScript Calculator function (Type 4).
/// Implements evaluation using a restricted PostScript interpreter.
/// </summary>
public sealed class PostScriptPdfFunction : PdfFunction
{
    private readonly PostScriptEvaluator _evaluator;
    private readonly PostScriptFunction? _compiled;
    private readonly float[] _clampedInput;
    private readonly ILogger<PostScriptPdfFunction> _logger;
    private bool _isFailureLogged;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostScriptPdfFunction"/> class.
    /// </summary>
    /// <param name="evaluator">The PostScript expression evaluator.</param>
    /// <param name="domain">Domain entries.</param>
    /// <param name="range">Range entries.</param>
    /// <param name="compiled">Compiled function producing all outputs, or null to evaluate by the evaluator.</param>
    /// <param name="logger">Logger for evaluation failures.</param>
    private PostScriptPdfFunction(PostScriptEvaluator evaluator, PdfRange[] domain, PdfRange[] range, PostScriptFunction? compiled, ILogger<PostScriptPdfFunction> logger)
        : base(domain.Length, range.Length, domain, range)
    {
        _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
        _compiled = compiled;
        _clampedInput = new float[domain.Length];
        _logger = logger;
    }

    /// <inheritdoc />
    public override void Evaluate(ref float input, ref float output)
    {
        ref float clampedInput = ref MemoryMarshal.GetReference(_clampedInput.AsSpan());

        for (int inputIndex = 0; inputIndex < InputCount; inputIndex++)
        {
            Unsafe.Add(ref clampedInput, inputIndex) = Domain[inputIndex].Clamp(Unsafe.Add(ref input, inputIndex));
        }

        // Fast path: compiled vector function if available.
        if (_compiled != null)
        {
            _compiled(ref clampedInput, ref output);
        }
        else
        {
            Interpret(ref output);
        }

        ClampOutput(ref output);
    }

    private void Interpret(ref float output)
    {
        Stack<PostScriptToken> stack = [];

        foreach (float value in _clampedInput)
        {
            stack.Push(new PostScriptNumber(value));
        }

        try
        {
            _evaluator.EvaluateTokens(stack);
        }
        catch (InvalidOperationException exception)
        {
            stack.Clear();

            if (!_isFailureLogged)
            {
                _isFailureLogged = true;
                _logger.LogWarning(exception, "A PostScript function failed for some of its inputs; it gives zeros for them.");
            }
        }

        for (int outputIndex = OutputCount - 1; outputIndex >= 0; outputIndex--)
        {
            float result = 0f;

            while (stack.Count > 0)
            {
                PostScriptToken value = stack.Pop();

                if (value is PostScriptNumber number)
                {
                    result = number.Number;
                    break;
                }
            }

            Unsafe.Add(ref output, outputIndex) = result;
        }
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

        PostScriptEvaluator evaulator = new(streamBlock.Span, appendExec: true, functionObject.Document.LoggerFactory.CreateLogger<PostScriptEvaluator>());
        PdfRange[] domainRanges = PdfRange.FromArray(domain);
        PdfRange[] outputRanges = PdfRange.FromArray(range);

        List<string> parameterNames = new(capacity: domainRanges.Length);
        for (int i = 0; i < domainRanges.Length; i++)
        {
            parameterNames.Add((i == 0) ? "x" : "x" + i);
        }

        PostScriptCompilationResult compilation = evaulator.Compile(parameterNames, outputRanges.Length);

        ILogger<PostScriptPdfFunction> logger = functionObject.Document.LoggerFactory.CreateLogger<PostScriptPdfFunction>();

        if (compilation.Status == PostScriptCompilationStatus.Invalid)
        {
            logger.LogWarning("PostScript function {Reference} is not valid; it is ignored.", functionObject.Reference);
            return null;
        }

        return new PostScriptPdfFunction(evaulator, domainRanges, outputRanges, compilation.Function, logger);
    }
}
