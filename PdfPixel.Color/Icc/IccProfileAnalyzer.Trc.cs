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

    /// <summary>
    /// Determines whether the curve is the sRGB curve: encoded back to sRGB, its values are its inputs.
    /// </summary>
    private static bool IsSrgbTrc(IccTrc trc)
    {
        for (int i = 0; i < TrcComparisonPoints; i++)
        {
            float x = i / (float)(TrcComparisonPoints - 1);
            Vector4 luminance = new(0f, trc.Evaluator.Evaluate(x), 0f, 1f);
            float encoded = IccTransforms.XyzD50ToSrgbGrayTransform.Transform(luminance).X;

            if (Math.Abs(encoded - x) > TrcTolerance)
            {
                return false;
            }
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsPassthroughTrc(IccTrc[] trcs, int channelCount)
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
    internal static bool IsIdentityTrc(IccTrc trc)
    {
        if (trc == null)
        {
            return true;
        }

        return trc.Type switch
        {
            IccTrcType.None => true,
            IccTrcType.Sampled => IsLinearSampledCurve(trc.Samples),
            IccTrcType.Gamma => Math.Abs(trc.Gamma - 1.0f) < IdentityTolerance,
            IccTrcType.Parametric => IsIdentityParametric(trc.ParametricType, trc.Parameters),
            _ => false
        };
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static bool IsLinearSampledCurve(float[]? samples)
    {
        if (samples == null || samples.Length == 0)
        {
            return true;
        }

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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsIdentityParametric(IccTrcParametricType type, float[]? parameters)
    {
        if (parameters == null)
        {
            return true;
        }

        return type switch
        {
            IccTrcParametricType.Gamma => parameters.Length >= 1 && Math.Abs(parameters[0] - 1.0f) < IdentityTolerance,
            _ => false
        };
    }
}
