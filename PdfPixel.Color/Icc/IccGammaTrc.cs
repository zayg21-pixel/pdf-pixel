using PdfPixel.Color.Functions;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A gamma curve: y = x^g. A curveType with one entry, or parametric function type 0.
/// </summary>
public readonly struct IccGammaTrc : IIccTrc
{
    private readonly FastPowSeriesDegree3 _pow;

    /// <summary>
    /// Initializes the curve from its exponent.
    /// </summary>
    /// <param name="gamma">Exponent (g).</param>
    public IccGammaTrc(float gamma)
    {
        Gamma = gamma;
        _pow = new FastPowSeriesDegree3(gamma);
    }

    /// <summary>
    /// Exponent (g).
    /// </summary>
    public float Gamma { get; }

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x) => _pow.Evaluate(x);

    /// <inheritdoc />
    public IIccTrc Invert()
    {
        if (Gamma <= 0f)
        {
            return IccTrcInverseSampler.Sample(this);
        }

        return new IccGammaTrc(1f / Gamma);
    }
}
