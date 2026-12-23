using PdfPixel.Color.Functions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A gamma curve: y = x^g. A curveType with one entry, or parametric function type 0.
/// </summary>
public readonly struct IccGammaTrc : IIccTrc
{
    private readonly float[] _powTable;

    /// <summary>
    /// Initializes the curve from its exponent.
    /// </summary>
    /// <param name="gamma">Exponent (g).</param>
    public IccGammaTrc(float gamma)
    {
        Gamma = gamma;
        _powTable = PowTable.Create(gamma);
    }

    /// <summary>
    /// Exponent (g).
    /// </summary>
    public float Gamma { get; }

    /// <summary>
    /// Reference to the first value of the <see cref="PowTable"/> table of the curve.
    /// </summary>
    internal ref float PowTableReference => ref MemoryMarshal.GetReference(_powTable.AsSpan());

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x) => PowTable.Evaluate(x, ref PowTableReference);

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
