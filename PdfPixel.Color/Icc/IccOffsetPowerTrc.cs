using PdfPixel.Color.Functions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A power curve with offsets: y = (a * x + b)^g + c from x = -b / a on, y = c below it.
/// Parametric function type 2, or type 1 when c is 0.
/// </summary>
public readonly struct IccOffsetPowerTrc : IIccTrc
{
    private readonly float[] _powTable;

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
        _powTable = PowTable.Create(gamma);
        Breakpoint = (scale != 0f) ? -offset / scale : 0f;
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

    /// <summary>
    /// Input the power part starts at (-b / a).
    /// </summary>
    public float Breakpoint { get; }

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
            ? OutputOffset
            : PowTable.Evaluate((Scale * x) + Offset, ref PowTableReference) + OutputOffset;
    }

    /// <inheritdoc />
    public IIccTrc Invert()
    {
        // y = (a * x + b)^g + c gives x = (a^-g * y - c * a^-g)^(1 / g) - b / a, when the curve has no flat start.
        bool isInvertible = Gamma > 0f
            && Scale > 0f
            && Offset >= 0f
            && OutputOffset <= 0f
            && IccProfileAnalyzer.IsFullRangeTrc(this);

        if (!isInvertible)
        {
            return IccTrcInverseSampler.Sample(this);
        }

        float inverseScale = MathF.Pow(Scale, -Gamma);

        return new IccOffsetPowerTrc(1f / Gamma, inverseScale, -OutputOffset * inverseScale, -Offset / Scale);
    }
}
