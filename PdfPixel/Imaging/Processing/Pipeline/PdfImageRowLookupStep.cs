using PdfPixel.Color.Transform;
using PdfPixel.Parsing;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Converts packed single-component samples of 1 to 16 bits to float colors through a table holding
/// the <see cref="PdfColorSampler"/> result of every code. An alpha channel following the component, at the
/// same bit depth, becomes a float in the range 0 to 1.
/// </summary>
public sealed class PdfImageRowLookupStep : IPdfImageRowProcessingStep
{
    private const int MaximumBitsPerComponent = 16;

    private readonly int _width;
    private readonly int _bitsPerComponent;
    private readonly bool _isPowerOfTwoDepth;
    private readonly int _outputComponentCount;
    private readonly bool _hasAlpha;
    private readonly int _requiredInputBits;
    private readonly float _alphaScale;
    private readonly float[] _colors;
    private readonly int _outputSampleCount;

    /// <summary>
    /// Initializes a step converting rows of <paramref name="width"/> pixels.
    /// </summary>
    /// <param name="sampler">Sampler each code's color is taken from, reading one component in the range 0 to 1.</param>
    /// <param name="width">Number of pixels in each row.</param>
    /// <param name="bitsPerComponent">Bit depth of each sample, 1 to 16.</param>
    /// <param name="outputComponentCount">Number of color components the sampler produces.</param>
    /// <param name="hasAlpha">Whether an alpha channel follows the component of each pixel.</param>
    public PdfImageRowLookupStep(PdfColorSampler sampler, int width, int bitsPerComponent, int outputComponentCount, bool hasAlpha)
    {
        if (sampler == null)
        {
            throw new ArgumentNullException(nameof(sampler));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        }

        if (bitsPerComponent < 1 || bitsPerComponent > MaximumBitsPerComponent)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Bits per component must be 1 to 16.");
        }

        if (outputComponentCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(outputComponentCount), "Output component count must be positive.");
        }

        _width = width;
        _bitsPerComponent = bitsPerComponent;
        _isPowerOfTwoDepth = (bitsPerComponent & (bitsPerComponent - 1)) == 0;
        _outputComponentCount = outputComponentCount;
        _hasAlpha = hasAlpha;
        _requiredInputBits = width * (hasAlpha ? 2 : 1) * bitsPerComponent;

        int codeCount = 1 << bitsPerComponent;
        float maximumCode = codeCount - 1;
        _alphaScale = 1f / maximumCode;
        _colors = new float[codeCount * outputComponentCount];

        var component = new float[1];
        var color = new float[Math.Max(outputComponentCount, sampler.OutputComponentCount)];

        for (int code = 0; code < codeCount; code++)
        {
            component[0] = code / maximumCode;
            sampler.Sample(ref component[0], ref color[0]);
            color.AsSpan(0, outputComponentCount).CopyTo(_colors.AsSpan(code * outputComponentCount, outputComponentCount));
        }

        _outputSampleCount = width * (outputComponentCount + (hasAlpha ? 1 : 0));
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => _outputSampleCount * sizeof(float);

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
        if ((long)input.Length * 8 < _requiredInputBits)
        {
            throw new ArgumentException("The input row holds fewer samples than the step converts.", nameof(input));
        }

        Span<float> destination = MemoryMarshal.Cast<byte, float>(output);

        if (!_isPowerOfTwoDepth || Unsafe.AreSame(ref MemoryMarshal.GetReference(input), ref MemoryMarshal.GetReference(output)))
        {
            LookupFromEnd(input, destination);
        }
        else if (_hasAlpha)
        {
            LookupWithAlpha(input, destination);
        }
        else
        {
            LookupOpaque(input, destination);
        }
    }

    /// <summary>
    /// Looks the pixels up from the last to the first, each pixel's codes read before its floats are written, so that
    /// the floats, wider than the codes, never reach a code still to be read in the row they share; also reads the
    /// depths the fixed-length reader does not.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void LookupFromEnd(in ReadOnlySpan<byte> input, in Span<float> destination)
    {
        ref byte sourceReference = ref MemoryMarshal.GetReference(input);
        ref float colorsReference = ref _colors[0];
        int samplesPerPixel = _hasAlpha ? 2 : 1;
        int pixelStride = _outputComponentCount + (_hasAlpha ? 1 : 0);
        ref float pixel = ref Unsafe.Add(ref MemoryMarshal.GetReference(destination), (_width - 1) * pixelStride);

        for (int x = _width - 1; x >= 0; x--)
        {
            int sampleIndex = x * samplesPerPixel;
            uint code = PdfPackedSamples.Read(ref sourceReference, sampleIndex, _bitsPerComponent);
            float alpha = 0;

            if (_hasAlpha)
            {
                alpha = PdfPackedSamples.Read(ref sourceReference, sampleIndex + 1, _bitsPerComponent) * _alphaScale;
            }

            ref float color = ref Unsafe.Add(ref colorsReference, (int)code * _outputComponentCount);

            for (int component = 0; component < _outputComponentCount; component++)
            {
                Unsafe.Add(ref pixel, component) = Unsafe.Add(ref color, component);
            }

            if (_hasAlpha)
            {
                Unsafe.Add(ref pixel, _outputComponentCount) = alpha;
            }

            pixel = ref Unsafe.Add(ref pixel, -pixelStride);
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void LookupOpaque(in ReadOnlySpan<byte> input, in Span<float> destination)
    {
        UintBitReaderFixedLength reader = new(input, _bitsPerComponent);
        ref float colorsReference = ref _colors[0];
        ref float destinationReference = ref MemoryMarshal.GetReference(destination);
        int destinationIndex = 0;

        for (int x = 0; x < _width; x++)
        {
            int colorStart = (int)reader.Read() * _outputComponentCount;

            for (int component = 0; component < _outputComponentCount; component++)
            {
                Unsafe.Add(ref destinationReference, destinationIndex++) = Unsafe.Add(ref colorsReference, colorStart + component);
            }
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void LookupWithAlpha(in ReadOnlySpan<byte> input, in Span<float> destination)
    {
        UintBitReaderFixedLength reader = new(input, _bitsPerComponent);
        ref float colorsReference = ref _colors[0];
        ref float destinationReference = ref MemoryMarshal.GetReference(destination);
        int destinationIndex = 0;

        for (int x = 0; x < _width; x++)
        {
            int colorStart = (int)reader.Read() * _outputComponentCount;

            for (int component = 0; component < _outputComponentCount; component++)
            {
                Unsafe.Add(ref destinationReference, destinationIndex++) = Unsafe.Add(ref colorsReference, colorStart + component);
            }

            Unsafe.Add(ref destinationReference, destinationIndex++) = reader.Read() * _alphaScale;
        }
    }
}
