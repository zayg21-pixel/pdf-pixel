using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc;

/// <summary>
/// A sampled curve, interpolated linearly between its evenly spaced samples. A curveType with several entries, or a
/// table of a LUT tag.
/// </summary>
public sealed class IccSampledTrc : IIccTrc
{
    // The last sample is repeated once, so it reads as a pair too.
    private readonly float[] _paddedSamples;
    private readonly float _lastSamplePosition;

    /// <summary>
    /// Initializes the curve from its samples. A curve without samples leaves its input unchanged.
    /// </summary>
    /// <param name="samples">Sample values (normalized 0..1), the first one for the input 0, the last one for 1.</param>
    public IccSampledTrc(float[] samples)
    {
        Samples = (samples == null || samples.Length == 0) ? [0f, 1f] : samples;

        _paddedSamples = new float[Samples.Length + 1];
        Samples.CopyTo(_paddedSamples, 0);
        _paddedSamples[Samples.Length] = Samples[Samples.Length - 1];
        _lastSamplePosition = Samples.Length - 1;
    }

    /// <summary>
    /// Sample values (normalized 0..1), at least one.
    /// </summary>
    public float[] Samples { get; }

    /// <summary>
    /// The first sample. The others follow it, the last one repeated once.
    /// </summary>
    internal ref float FirstSample => ref MemoryMarshal.GetReference(_paddedSamples.AsSpan());

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public float Evaluate(float x)
    {
        float position = Math.Max(x * _lastSamplePosition, 0f);
        var index = (int)position;
        ref float low = ref GetSamplePair(index);

        return low + ((position - index) * (Unsafe.Add(ref low, 1) - low));
    }

    /// <inheritdoc />
    public IIccTrc Invert() => IccTrcInverseSampler.Sample(this);

    /// <summary>
    /// Returns the sample at <paramref name="index"/>, which the next sample follows.
    /// </summary>
    /// <param name="index">The index of the first sample.</param>
    /// <returns>The first sample of the pair, or of the last pair past the last sample.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref float GetSamplePair(int index)
    {
        if ((uint)index >= (uint)(_paddedSamples.Length - 1))
        {
            index = _paddedSamples.Length - 2;
        }

        return ref Unsafe.Add(ref FirstSample, index);
    }
}
