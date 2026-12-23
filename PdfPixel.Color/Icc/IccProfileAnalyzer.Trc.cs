using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.Icc;

public static partial class IccProfileAnalyzer
{
    private const int TrcComparisonPoints = 32;

    // Tolerance for the sRGB value a curve gives back: 16 steps of a 16-bit value
    private const float TrcTolerance = 16f / 65535f;

    // Tolerance for the gamma and the samples of a curve that leaves its input unchanged: one step of a 16-bit value
    private const float IdentityTolerance = 1f / 65535f;

    // Tolerance for the ends of a parametric curve, whose parameters are rounded: 4 steps of a 16-bit value
    private const float EndpointTolerance = 4f / 65535f;

    /// <summary>
    /// Determines whether the curve maps 0 to 0 and 1 to 1.
    /// </summary>
    internal static bool IsFullRangeTrc(IIccTrc trc)
        => Math.Abs(trc.Evaluate(0f)) <= EndpointTolerance && Math.Abs(trc.Evaluate(1f) - 1f) <= EndpointTolerance;

    /// <summary>
    /// Determines whether the curve is the sRGB curve: encoded back to sRGB, its values are its inputs.
    /// </summary>
    private static bool IsSrgbTrc(IIccTrc trc)
    {
        var colors = new Vector4[TrcComparisonPoints];

        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = new Vector4(0f, trc.Evaluate(i / (float)(TrcComparisonPoints - 1)), 0f, 1f);
        }

        IccTransforms.XyzD50ToSrgbGrayTransform.Transform(colors);

        for (int i = 0; i < colors.Length; i++)
        {
            if (Math.Abs(colors[i].X - (i / (float)(TrcComparisonPoints - 1))) > TrcTolerance)
            {
                return false;
            }
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsPassthroughTrc(IIccTrc[] trcs, int channelCount)
    {
        for (int i = 0; i < channelCount; i++)
        {
            if (!IsIdentityTrc(trcs[i]))
            {
                return false;
            }
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsIdentityTrc(IIccTrc trc)
    {
        if (trc == null)
        {
            return true;
        }

        return trc switch
        {
            IccGammaTrc gammaTrc => Math.Abs(gammaTrc.Gamma - 1.0f) < IdentityTolerance,
            IccSampledTrc sampledTrc => IsLinearSampledCurve(sampledTrc.Samples),
            _ => false
        };
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static bool IsLinearSampledCurve(float[] samples)
    {
        int length = samples.Length;

        if (Math.Abs(samples[0]) > IdentityTolerance || Math.Abs(samples[length - 1] - 1.0f) > IdentityTolerance)
        {
            return false;
        }

        float lastIndex = length - 1;
        for (int i = 1; i < length - 1; i++)
        {
            if (Math.Abs(samples[i] - i / lastIndex) > IdentityTolerance)
            {
                return false;
            }
        }

        return true;
    }
}
