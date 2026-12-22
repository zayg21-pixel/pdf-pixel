using PdfPixel.Objects;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Maps float samples in the range 0 to 1 onto the ranges of a /Decode array (ISO 32000-2 8.9.5.2), one range per
/// component; channels after the components are left as they are.
/// </summary>
public sealed class PdfImageRowDecodeStep : IPdfImageRowProcessingStep
{
    // The minimum and the scale of every channel, repeated over a whole number of pixels as long as a whole number of
    // vectors; channels after the components map onto themselves.
    private readonly float[] _minimumPattern;
    private readonly float[] _scalePattern;

    /// <summary>
    /// Initializes a step mapping components onto <paramref name="decode"/>.
    /// </summary>
    /// <param name="decode">The range of each component.</param>
    /// <param name="channelCount">The number of channels of a pixel: the components, then any others.</param>
    public PdfImageRowDecodeStep(PdfRange[] decode, int channelCount)
    {
        if (decode == null || decode.Length == 0)
        {
            throw new ArgumentException("At least one decode range is required.", nameof(decode));
        }

        if (channelCount < decode.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(channelCount), "A pixel holds fewer channels than decode ranges.");
        }

        int patternLength = channelCount * Vector<float>.Count;
        _minimumPattern = new float[patternLength];
        _scalePattern = new float[patternLength];

        for (int index = 0; index < patternLength; index++)
        {
            int channel = index % channelCount;

            if (channel < decode.Length)
            {
                _minimumPattern[index] = decode[channel].Min;
                _scalePattern[index] = decode[channel].Max - decode[channel].Min;
            }
            else
            {
                _minimumPattern[index] = 0f;
                _scalePattern[index] = 1f;
            }
        }
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => inputLength;

    /// <inheritdoc />
    public PdfImageOutputRow GetOutputRow(int inputRowIndex) => new(inputRowIndex, hasNextRow: false);

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output, int inputRowIndex) => Process(input, output);

    /// <inheritdoc />
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public void Process(ReadOnlySpan<byte> input, Span<byte> output)
    {
        ReadOnlySpan<float> samples = MemoryMarshal.Cast<byte, float>(input);
        int sampleCount = samples.Length;
        int patternLength = _minimumPattern.Length;
        ref float sample = ref MemoryMarshal.GetReference(samples);
        ref float destination = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(output));
        ref float minimum = ref MemoryMarshal.GetReference(_minimumPattern.AsSpan());
        ref float scale = ref MemoryMarshal.GetReference(_scalePattern.AsSpan());
        int index = 0;

        if (Vector.IsHardwareAccelerated)
        {
            int vectorLength = Vector<float>.Count;

            for (; index + patternLength <= sampleCount; index += patternLength)
            {
                for (int offset = 0; offset < patternLength; offset += vectorLength)
                {
                    Vector<float> samplesVector = Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref sample, index + offset)));
                    Vector<float> minimumVector = Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref minimum, offset)));
                    Vector<float> scaleVector = Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref scale, offset)));

                    Unsafe.WriteUnaligned(ref Unsafe.As<float, byte>(ref Unsafe.Add(ref destination, index + offset)), minimumVector + (samplesVector * scaleVector));
                }
            }
        }

        for (int offset = 0; index < sampleCount; index++)
        {
            Unsafe.Add(ref destination, index) = Unsafe.Add(ref minimum, offset) + (Unsafe.Add(ref sample, index) * Unsafe.Add(ref scale, offset));

            offset++;

            if (offset == patternLength)
            {
                offset = 0;
            }
        }
    }
}
