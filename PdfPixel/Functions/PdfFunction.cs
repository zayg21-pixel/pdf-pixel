using System;
using System.Runtime.CompilerServices;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Functions;

/// <summary>
/// Abstract base class for all PDF function types. Provides evaluation interface and helpers.
/// </summary>
public abstract class PdfFunction
{
    /// <summary>
    /// Initializes the function with its input and output counts, input domain and optional output range.
    /// </summary>
    protected PdfFunction(int inputCount, int outputCount, PdfRange[] domain, PdfRange[]? range)
    {
        InputCount = inputCount;
        OutputCount = outputCount;
        Domain = domain;
        Range = range;
    }

    /// <summary>
    /// Number of input values.
    /// </summary>
    public int InputCount { get; }

    /// <summary>
    /// Number of output values.
    /// </summary>
    public int OutputCount { get; }

    /// <summary>
    /// Input domain, one entry per input dimension.
    /// </summary>
    public PdfRange[] Domain { get; }

    /// <summary>
    /// Optional output range, one entry per output component; <see langword="null"/> means unbounded.
    /// </summary>
    public PdfRange[]? Range { get; }

    /// <summary>
    /// Evaluates the function. The input values are left unchanged; the inputs and the outputs must not overlap.
    /// </summary>
    /// <param name="input">First of <see cref="InputCount"/> consecutive input values.</param>
    /// <param name="output">First of <see cref="OutputCount"/> consecutive values receiving the result.</param>
    public abstract void Evaluate(ref float input, ref float output);

    /// <summary>
    /// Gets the function type from the specified PDF function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>Function type enum value.</returns>
    internal static PdfFunctionType GetFunctionType(PdfObject functionObject)
    {
        if (functionObject == null || functionObject.Dictionary == null)
        {
            return PdfFunctionType.Unknown;
        }

        int typeValue = functionObject.Dictionary.GetIntegerOrDefault(PdfTokens.FunctionTypeKey);

        switch (typeValue)
        {
            case 0:
                return PdfFunctionType.Sampled;

            case 2:
                return PdfFunctionType.Exponential;

            case 3:
                return PdfFunctionType.Stitching;

            case 4:
                return PdfFunctionType.PostScript;

            default:
                return PdfFunctionType.Unknown;
        }
    }

    /// <summary>
    /// Clamps each output value to the corresponding entry of <see cref="Range"/>.
    /// </summary>
    /// <param name="output">First of <see cref="OutputCount"/> consecutive output values.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected void ClampOutput(ref float output)
    {
        if (Range == null)
        {
            return;
        }

        int count = Math.Min(OutputCount, Range.Length);
        for (int i = 0; i < count; i++)
        {
            ref float value = ref Unsafe.Add(ref output, i);
            value = Range[i].Clamp(value);
        }
    }
}
