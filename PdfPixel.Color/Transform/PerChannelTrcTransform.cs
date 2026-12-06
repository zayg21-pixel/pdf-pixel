using PdfPixel.Color.Icc;
using PdfPixel.Color.Icc.Trc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
#if !NETSTANDARD2_0
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Color.Transform;

/// <summary>
/// Implements <see cref="IColorTransform"/> using direct ICC TRC evaluation for per-channel color mapping.
/// Each curve is sampled once and interpolated linearly between its samples.
/// </summary>
public sealed class PerChannelTrcTransform : IColorTransform
{
    private const int SampleCount = 4096;
    private const float LastSamplePosition = SampleCount - 1;
    private const int InverseOversampling = 4;

    private static readonly float[] OutOfRangeSamples = [1f, 1f];

    private readonly int _channelCount;
    private readonly float[] _samples0;
    private readonly float[] _samples1;
    private readonly float[] _samples2;
    private readonly float[] _samples3;

    /// <summary>
    /// Initializes a new instance of the <see cref="PerChannelTrcTransform"/> class from ICC transfer curves, or from
    /// their inverses. An inverse maps each output value to the smallest input the curve reaches it at, and clamps at
    /// the curve's ends; the curves are non-decreasing.
    /// </summary>
    /// <param name="trcs">Array of ICC transfer curves. Maximum 4 channels supported.</param>
    /// <param name="inverse">Whether each channel maps through the inverse of its curve.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public PerChannelTrcTransform(IccTrc[] trcs, bool inverse = false)
    {
        if (trcs == null || trcs.Length == 0)
        {
            _channelCount = 0;
            IsIdentity = true;
            _samples0 = Array.Empty<float>();
            _samples1 = Array.Empty<float>();
            _samples2 = Array.Empty<float>();
            _samples3 = Array.Empty<float>();
            return;
        }

        _channelCount = Math.Min(trcs.Length, 4);
        IsIdentity = IccProfileAnalyzer.IsPassthroughTrc(trcs, _channelCount);

        if (IsIdentity)
        {
            _samples0 = Array.Empty<float>();
            _samples1 = Array.Empty<float>();
            _samples2 = Array.Empty<float>();
            _samples3 = Array.Empty<float>();
            return;
        }

        // Always use sampled version of all curves; each array repeats its last sample once, so the last sample
        // reads as a pair too.
        var samples = new float[_channelCount][];
        for (int i = 0; i < _channelCount; i++)
        {
            IIccTrcEvaluator evaluator = trcs[i].Evaluator;

            if (inverse)
            {
                samples[i] = SampleInverse(evaluator);
            }
            else
            {
                var channelSamples = new float[SampleCount + 1];

                for (int j = 0; j < SampleCount; j++)
                {
                    float t = j / (float)(SampleCount - 1);
                    channelSamples[j] = evaluator.Evaluate(t);
                }

                channelSamples[SampleCount] = channelSamples[SampleCount - 1];
                samples[i] = channelSamples;
            }
        }

        _samples0 = samples[0];
        _samples1 = (_channelCount > 1) ? samples[1] : [];
        _samples2 = (_channelCount > 2) ? samples[2] : [];
        _samples3 = (_channelCount > 3) ? samples[3] : [];
    }

    /// <inheritdoc/>
    public bool IsIdentity { get; }

    /// <summary>
    /// Transforms the input color vector by evaluating each channel through its corresponding sampled TRC.
    /// </summary>
    /// <param name="color">The input color vector (normalized 0-1 range expected).</param>
    /// <returns>The transformed color vector.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public Vector4 Transform(Vector4 color)
    {
        if (IsIdentity)
        {
            return color;
        }

        switch (_channelCount)
        {
            case 1:
            {
                float position = Math.Max(color.X * LastSamplePosition, 0f);
                var index = (int)position;
                ref float red = ref GetSamplePair(_samples0, index);
                float value = red + ((position - index) * (Unsafe.Add(ref red, 1) - red));
                return new Vector4(value, 1f, 1f, 1f);
            }
            case 2:
            {
                Vector4 position = GetPosition(color);
                Vector4 floor = Floor(position);
                ref float red = ref GetSamplePair(_samples0, (int)floor.X);
                ref float green = ref GetSamplePair(_samples1, (int)floor.Y);
                Vector4 low = new(red, green, 1f, 1f);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), 1f, 1f);
                return low + ((position - floor) * (high - low));
            }
            case 3:
            {
                Vector4 position = GetPosition(color);
                Vector4 floor = Floor(position);
                ref float red = ref GetSamplePair(_samples0, (int)floor.X);
                ref float green = ref GetSamplePair(_samples1, (int)floor.Y);
                ref float blue = ref GetSamplePair(_samples2, (int)floor.Z);
                Vector4 low = new(red, green, blue, 1f);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), 1f);
                return low + ((position - floor) * (high - low));
            }
            default:
            {
                Vector4 position = GetPosition(color);
                Vector4 floor = Floor(position);
                ref float red = ref GetSamplePair(_samples0, (int)floor.X);
                ref float green = ref GetSamplePair(_samples1, (int)floor.Y);
                ref float blue = ref GetSamplePair(_samples2, (int)floor.Z);
                ref float alpha = ref GetSamplePair(_samples3, (int)floor.W);
                Vector4 low = new(red, green, blue, alpha);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), Unsafe.Add(ref alpha, 1));
                return low + ((position - floor) * (high - low));
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 GetPosition(Vector4 color) => Vector4.Max(color * LastSamplePosition, Vector4.Zero);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector4 Floor(Vector4 position)
    {
#if NETSTANDARD2_0
        return new((int)position.X, (int)position.Y, (int)position.Z, (int)position.W);
#else
        return Vector128.Floor(position.AsVector128()).AsVector4();
#endif
    }

    /// <summary>
    /// Returns the sample at <paramref name="index"/>, which the next sample follows.
    /// </summary>
    /// <param name="samples">The samples, the last one repeated once.</param>
    /// <param name="index">The index of the first sample.</param>
    /// <returns>The first sample of the pair, or of a pair of ones past the last sample.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref float GetSamplePair(float[] samples, int index)
    {
        float[] source = samples;

        if ((uint)index >= (uint)(samples.Length - 1))
        {
            source = OutOfRangeSamples;
            index = 0;
        }

#if NETSTANDARD2_0
        return ref Unsafe.Add(ref source[0], index);
#else
        return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(source), index);
#endif
    }

    /// <summary>
    /// Samples the inverse of the curve of <paramref name="evaluator"/>: the curve is evaluated once at
    /// <see cref="InverseOversampling"/> times the sample density, kept non-decreasing, and each output value is
    /// interpolated between the two curve samples around it in one sweep. Values below the curve's start map to 0,
    /// values above its end to 1.
    /// </summary>
    private static float[] SampleInverse(IIccTrcEvaluator evaluator)
    {
        int curveCount = SampleCount * InverseOversampling;
        var curve = new float[curveCount];
        float highest = float.MinValue;

        for (int index = 0; index < curveCount; index++)
        {
            highest = Math.Max(highest, evaluator.Evaluate(index / (float)(curveCount - 1)));
            curve[index] = highest;
        }

        var inverse = new float[SampleCount + 1];
        int curveIndex = 0;

        for (int index = 0; index < SampleCount; index++)
        {
            float value = index / (float)(SampleCount - 1);

            if (value <= curve[0])
            {
                inverse[index] = 0f;
            }
            else if (value >= curve[curveCount - 1])
            {
                inverse[index] = 1f;
            }
            else
            {
                while (curve[curveIndex + 1] < value)
                {
                    curveIndex++;
                }

                float span = curve[curveIndex + 1] - curve[curveIndex];
                float fraction = (span > 0f) ? (value - curve[curveIndex]) / span : 0f;
                inverse[index] = (curveIndex + fraction) / (curveCount - 1);
            }
        }

        inverse[SampleCount] = inverse[SampleCount - 1];

        return inverse;
    }
}
