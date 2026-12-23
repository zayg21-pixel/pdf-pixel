using PdfPixel.Color.Functions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A power curve with a linear start: y = (a * x + b)^g + e from x = d on, y = c * x + f below it.
/// Parametric function type 4, or type 3 when e and f are 0.
/// </summary>
public readonly struct IccLinearPowerTrc : IIccTrc
{
    // Largest step between the two parts of a curve its formula is still inverted with: one step of a 16-bit value
    private const float BreakpointTolerance = 1f / 65535f;

    private readonly float[] _powTable;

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
        _powTable = PowTable.Create(gamma);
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
    public float Evaluate(float x)
    {
        return (x < Breakpoint)
            ? (Slope * x) + LinearOffset
            : PowTable.Evaluate((Scale * x) + Offset, ref PowTableReference) + PowerOffset;
    }

    /// <inheritdoc />
    public IIccTrc Invert()
    {
        // The linear part inverts to x = y / c - f / c, the power part to x = (a^-g * y - e * a^-g)^(1 / g) - b / a.
        bool hasLinearPart = Breakpoint > 0f;
        float powerStart = hasLinearPart ? Breakpoint : 0f;
        float powerStartOutput = hasLinearPart ? (Slope * Breakpoint) + LinearOffset : 0f;

        bool isInvertible = Gamma > 0f
            && Scale > 0f
            && Breakpoint < 1f
            && (!hasLinearPart || Slope > 0f)
            && (Scale * powerStart) + Offset >= 0f
            && powerStartOutput >= PowerOffset
            && (!hasLinearPart || Math.Abs(Evaluate(powerStart) - powerStartOutput) <= BreakpointTolerance)
            && IccProfileAnalyzer.IsFullRangeTrc(this);

        if (!isInvertible)
        {
            return IccTrcInverseSampler.Sample(this);
        }

        float inverseScale = MathF.Pow(Scale, -Gamma);

        return new IccLinearPowerTrc(
            1f / Gamma,
            inverseScale,
            -PowerOffset * inverseScale,
            hasLinearPart ? 1f / Slope : 0f,
            powerStartOutput,
            -Offset / Scale,
            hasLinearPart ? -LinearOffset / Slope : 0f);
    }
}
