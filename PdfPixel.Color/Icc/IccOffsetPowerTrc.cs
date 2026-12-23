using PdfPixel.Color.Functions;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A power curve with offsets: y = (a * x + b)^g + c from x = -b / a on, y = c below it.
/// Parametric function type 2, or type 1 when c is 0.
/// </summary>
public sealed class IccOffsetPowerTrc : IIccTrc
{
    private readonly FastPowSeriesDegree3 _pow;
    private readonly float _breakpoint;

    /// <summary>
    /// Initializes the curve from its parameters.
    /// </summary>
    /// <param name="gamma">Exponent (g).</param>
    /// <param name="scale">Scale of the input (a).</param>
    /// <param name="offset">Offset of the scaled input (b).</param>
    /// <param name="outputOffset">Offset of the output (c).</param>
    public IccOffsetPowerTrc(float gamma, float scale, float offset, float outputOffset)
    {
        Gamma = gamma;
        Scale = scale;
        Offset = offset;
        OutputOffset = outputOffset;
        _pow = new FastPowSeriesDegree3(gamma);
        _breakpoint = (scale != 0f) ? -offset / scale : 0f;
    }

    /// <summary>
    /// Exponent (g).
    /// </summary>
    public float Gamma { get; }

    /// <summary>
    /// Scale of the input (a).
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Offset of the scaled input (b).
    /// </summary>
    public float Offset { get; }

    /// <summary>
    /// Offset of the output (c).
    /// </summary>
    public float OutputOffset { get; }

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x)
    {
        return (x < _breakpoint)
            ? OutputOffset
            : _pow.Evaluate((Scale * x) + Offset) + OutputOffset;
    }
}
