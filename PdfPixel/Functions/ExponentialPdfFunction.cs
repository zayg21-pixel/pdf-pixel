using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PdfPixel.Color.Functions;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Functions;

/// <summary>
/// Represents a PDF exponential interpolation function (Type 2).
/// </summary>
public sealed class ExponentialPdfFunction : PdfFunction
{
    private readonly float[] _c0;
    private readonly float[] _cDifference;
    private readonly float _exponent;
    private readonly FastPow _fastPow;

    /// <summary>
    /// Initializes the function interpolating between <paramref name="c0"/> and <paramref name="c1"/>.
    /// </summary>
    /// <param name="c0">The output values at input 0.</param>
    /// <param name="c1">The output values at input 1, as many as in <paramref name="c0"/>.</param>
    /// <param name="exponent">The interpolation exponent; 1 interpolates linearly.</param>
    /// <param name="domain">The input domain.</param>
    /// <param name="range">The output range, one entry per output value, or <see langword="null"/> when unbounded.</param>
    public ExponentialPdfFunction(float[] c0, float[] c1, float exponent, in PdfRange domain, PdfRange[]? range)
        : base(
            inputCount: 1,
            Math.Min(
                (c0 ?? throw new ArgumentNullException(nameof(c0))).Length,
                (c1 ?? throw new ArgumentNullException(nameof(c1))).Length),
            [domain],
            range)
    {
        _c0 = c0;
        _cDifference = new float[OutputCount];

        for (int i = 0; i < _cDifference.Length; i++)
        {
            _cDifference[i] = c1[i] - c0[i];
        }

        _exponent = exponent;
        _fastPow = new FastPow(_exponent);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public override void Evaluate(ref float input, ref float output)
    {
        float x = Domain[0].Clamp(input);

        float xExp = _fastPow.Evaluate(x);
        ref float c0 = ref MemoryMarshal.GetReference(_c0.AsSpan());
        ref float cDifference = ref MemoryMarshal.GetReference(_cDifference.AsSpan());

        for (int componentIndex = 0; componentIndex < OutputCount; componentIndex++)
        {
            Unsafe.Add(ref output, componentIndex) = Unsafe.Add(ref c0, componentIndex) + (xExp * Unsafe.Add(ref cDifference, componentIndex));
        }

        ClampOutput(ref output);
    }

    /// <summary>
    /// Creates an ExponentialPdfFunction from a PDF function object.
    /// </summary>
    /// <param name="functionObject">PDF function object.</param>
    /// <returns>ExponentialPdfFunction instance, or null if invalid.</returns>
    internal static ExponentialPdfFunction? FromObject(PdfObject functionObject)
    {
        if (functionObject == null)
        {
            return null;
        }

        float[]? c0 = functionObject.Dictionary.GetArray(PdfTokens.C0Key)?.GetFloatArray();
        float[]? c1 = functionObject.Dictionary.GetArray(PdfTokens.C1Key)?.GetFloatArray();
        float exponent = functionObject.Dictionary.GetFloatOrDefault(PdfTokens.FnNKey);
        float[]? domain = functionObject.Dictionary.GetArray(PdfTokens.DomainKey)?.GetFloatArray();
        float[]? range = functionObject.Dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();

        if (c0 == null || c0.Length == 0)
        {
            c0 = new float[] { 0f };
        }

        if (c1 == null || c1.Length == 0)
        {
            c1 = new float[] { 1f };
        }

        if (domain == null || domain.Length < 2)
        {
            domain = new float[] { 0f, 1f };
        }

        int componentCount = Math.Min(c0.Length, c1.Length);
        if (componentCount == 0)
        {
            return null;
        }

        PdfRange[]? rangeEntries = (range != null) ? PdfRange.FromArray(range) : null;

        return new ExponentialPdfFunction(c0, c1, exponent, new PdfRange(domain[0], domain[1]), rangeEntries);
    }
}
