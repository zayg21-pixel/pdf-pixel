using PdfPixel.Color.Icc;
using System;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Creates the color transform of ICC tone reproduction curves, one curve per channel, by the type of the curves.
/// </summary>
public static class TrcTransformFactory
{
    private const int MaximumChannelCount = 4;

    /// <summary>
    /// Creates the transform mapping each channel through its curve.
    /// </summary>
    /// <param name="trcs">The curve of each channel. Maximum 4 channels supported.</param>
    /// <returns>The transform.</returns>
    public static IColorTransform Create(IIccTrc[] trcs)
    {
        if (trcs == null
            || trcs.Length == 0
            || IccProfileAnalyzer.IsPassthroughTrc(trcs, Math.Min(trcs.Length, MaximumChannelCount)))
        {
            return new ChainedColorTransform();
        }

        if (AreAll<IccSampledTrc>(trcs))
        {
            return new SampledTrcTransform(Array.ConvertAll(trcs, trc => (IccSampledTrc)trc));
        }

        if (AreAll<IccGammaTrc>(trcs))
        {
            return new PerChannelTrcTransform<IccGammaTrc>(Array.ConvertAll(trcs, trc => (IccGammaTrc)trc));
        }

        if (AreAll<IccLinearPowerTrc>(trcs))
        {
            return new PerChannelTrcTransform<IccLinearPowerTrc>(Array.ConvertAll(trcs, trc => (IccLinearPowerTrc)trc));
        }

        if (AreAll<IccOffsetPowerTrc>(trcs))
        {
            return new PerChannelTrcTransform<IccOffsetPowerTrc>(Array.ConvertAll(trcs, trc => (IccOffsetPowerTrc)trc));
        }

        return new PerChannelTrcTransform<IIccTrc>(trcs);
    }

    /// <summary>
    /// Creates the transform mapping each channel through the inverse of its curve. An inverse maps each output value
    /// to the smallest input the curve reaches it at, and clamps at the curve's ends; the curves are non-decreasing.
    /// </summary>
    /// <param name="trcs">The curve of each channel. Maximum 4 channels supported.</param>
    /// <returns>The transform.</returns>
    public static IColorTransform CreateInverse(IIccTrc[] trcs)
    {
        if (trcs == null || trcs.Length == 0)
        {
            return new ChainedColorTransform();
        }

        return Create(Array.ConvertAll(trcs, trc => trc.Invert()));
    }

    private static bool AreAll<TTrc>(IIccTrc[] trcs)
        where TTrc : IIccTrc
    {
        return Array.TrueForAll(trcs, trc => trc is TTrc);
    }
}
