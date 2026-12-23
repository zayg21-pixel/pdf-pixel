using PdfPixel.Color.Functions;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A power curve with a linear start: y = (a * x + b)^g + e from x = d on, y = c * x + f below it.
/// Parametric function type 4, or type 3 when e and f are 0.
/// </summary>
public sealed class IccLinearPowerTrc : IIccTrc
{
    private readonly FastPowSeriesDegree3 _pow;

    /// <summary>
    /// Initializes the curve from its parameters.
    /// </summary>
    /// <param name="gamma">Exponent (g).</param>
    /// <param name="scale">Scale of the input of the power part (a).</param>
    /// <param name="offset">Offset of the scaled input of the power part (b).</param>
    /// <param name="slope">Slope of the linear part (c).</param>
    /// <param name="breakpoint">Input the power part starts at (d).</param>
    /// <param name="powerOffset">Offset of the output of the power part (e).</param>
    /// <param name="linearOffset">Offset of the output of the linear part (f).</param>
    public IccLinearPowerTrc(
        float gamma,
        float scale,
        float offset,
        float slope,
        float breakpoint,
        float powerOffset,
        float linearOffset)
    {
        Gamma = gamma;
        Scale = scale;
        Offset = offset;
        Slope = slope;
        Breakpoint = breakpoint;
        PowerOffset = powerOffset;
        LinearOffset = linearOffset;
        _pow = new FastPowSeriesDegree3(gamma);
    }

    /// <summary>
    /// Exponent (g).
    /// </summary>
    public float Gamma { get; }

    /// <summary>
    /// Scale of the input of the power part (a).
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Offset of the scaled input of the power part (b).
    /// </summary>
    public float Offset { get; }

    /// <summary>
    /// Slope of the linear part (c).
    /// </summary>
    public float Slope { get; }

    /// <summary>
    /// Input the power part starts at (d).
    /// </summary>
    public float Breakpoint { get; }

    /// <summary>
    /// Offset of the output of the power part (e).
    /// </summary>
    public float PowerOffset { get; }

    /// <summary>
    /// Offset of the output of the linear part (f).
    /// </summary>
    public float LinearOffset { get; }

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x)
    {
        return (x < Breakpoint)
            ? (Slope * x) + LinearOffset
            : _pow.Evaluate((Scale * x) + Offset) + PowerOffset;
    }
}
