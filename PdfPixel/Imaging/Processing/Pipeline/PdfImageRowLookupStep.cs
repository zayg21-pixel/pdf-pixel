using PdfPixel.Color.ColorSpace;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Converts packed palette indices of 1 to 16 bits to the palette's 8-bit lookup values, one per base component. An
/// alpha channel following the index, at the same bit depth, becomes an 8-bit alpha, and the lookup values are
/// multiplied by it.
/// </summary>
public sealed class PdfImageRowLookupStep : IPdfImageRowProcessingStep
{
    private const int MaximumBitsPerComponent = 16;
    private const int BitsPerByte = 8;
    private const uint ByteRounding = 128;

    private readonly int _width;
    private readonly int _bitsPerComponent;
    private readonly bool _isPowerOfTwoDepth;
    private readonly int _componentCount;
    private readonly bool _hasAlpha;
    private readonly int _pixelStride;
    private readonly bool _widens;
    private readonly int _requiredInputBits;
    private readonly byte[] _lookupValues;
    private readonly byte[]? _alphaValues;

    /// <summary>
    /// Initializes a step converting rows of <paramref name="width"/> pixels.
    /// </summary>
    /// <param name="palette">The palette the lookup values are taken from.</param>
    /// <param name="indexDecode">The range each index code is decoded onto before it selects a color.</param>
    /// <param name="width">Number of pixels in each row.</param>
    /// <param name="bitsPerComponent">Bit depth of each sample, 1 to 16.</param>
    /// <param name="hasAlpha">Whether an alpha channel follows the index of each pixel.</param>
    public PdfImageRowLookupStep(PdfPalette palette, in PdfRange indexDecode, int width, int bitsPerComponent, bool hasAlpha)
    {
        if (palette == null)
        {
            throw new ArgumentNullException(nameof(palette));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        }

        if (bitsPerComponent < 1 || bitsPerComponent > MaximumBitsPerComponent)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Bits per component must be 1 to 16.");
        }

        int componentCount = palette.BaseColorSpace.Components;
        int samplesPerPixel = hasAlpha ? 2 : 1;

        _width = width;
        _bitsPerComponent = bitsPerComponent;
        _isPowerOfTwoDepth = (bitsPerComponent & (bitsPerComponent - 1)) == 0;
        _componentCount = componentCount;
        _hasAlpha = hasAlpha;
        _pixelStride = componentCount + (hasAlpha ? 1 : 0);
        _widens = _pixelStride * BitsPerByte >= samplesPerPixel * bitsPerComponent;
        _requiredInputBits = width * samplesPerPixel * bitsPerComponent;

        int codeCount = 1 << bitsPerComponent;
        float maximumCode = codeCount - 1;
        _lookupValues = new byte[codeCount * componentCount];

        for (int code = 0; code < codeCount; code++)
        {
            int index = palette.GetIndex(indexDecode.Denormalize(code / maximumCode));

            for (int component = 0; component < componentCount; component++)
            {
                _lookupValues[(code * componentCount) + component] = palette.GetLookupValue(index, component);
            }
        }

        if (hasAlpha)
        {
            _alphaValues = new byte[codeCount];

            for (int code = 0; code < codeCount; code++)
            {
                _alphaValues[code] = (byte)Math.Round(code * byte.MaxValue / maximumCode, MidpointRounding.AwayFromZero);
            }
        }
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => _width * _pixelStride;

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

        bool isInPlace = Unsafe.AreSame(ref MemoryMarshal.GetReference(input), ref MemoryMarshal.GetReference(output));

        if (isInPlace || !_isPowerOfTwoDepth)
        {
            LookupByPixel(ref MemoryMarshal.GetReference(input), ref MemoryMarshal.GetReference(output));
        }
        else
        {
            LookupSequentially(input, output);
        }
    }

    /// <summary>
    /// Looks the pixels up one by one, each pixel's codes read before its lookup values are written: from the last to
    /// the first when the values are at least as wide as the codes, otherwise from the first to the last, so that the
    /// values never reach a code still to be read in the row they share; also reads the depths the fixed-length reader
    /// does not.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void LookupByPixel(ref byte source, ref byte destination)
    {
        int samplesPerPixel = _hasAlpha ? 2 : 1;
        int x = 0;
        int step = 1;

        if (_widens)
        {
            x = _width - 1;
            step = -1;
        }

        for (int count = 0; count < _width; count++, x += step)
        {
            int sampleIndex = x * samplesPerPixel;
            uint code = PdfPackedSamples.Read(ref source, sampleIndex, _bitsPerComponent);
            uint alphaCode = 0;

            if (_hasAlpha)
            {
                alphaCode = PdfPackedSamples.Read(ref source, sampleIndex + 1, _bitsPerComponent);
            }

            WritePixel(ref Unsafe.Add(ref destination, x * _pixelStride), code, alphaCode);
        }
    }

    /// <summary>
    /// Looks the pixels up from the first to the last, reading <paramref name="input"/> sequentially into a separate
    /// <paramref name="output"/>.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void LookupSequentially(in ReadOnlySpan<byte> input, in Span<byte> output)
    {
        UintBitReaderFixedLength reader = new(input, _bitsPerComponent);
        ref byte destination = ref MemoryMarshal.GetReference(output);

        for (int x = 0; x < _width; x++)
        {
            uint code = reader.Read();
            uint alphaCode = 0;

            if (_hasAlpha)
            {
                alphaCode = reader.Read();
            }

            WritePixel(ref destination, code, alphaCode);
            destination = ref Unsafe.Add(ref destination, _pixelStride);
        }
    }

    /// <summary>
    /// Writes the lookup values of <paramref name="code"/> at <paramref name="pixel"/>, followed, when the step has
    /// alpha, by the 8-bit alpha of <paramref name="alphaCode"/> the values are multiplied by.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void WritePixel(ref byte pixel, uint code, uint alphaCode)
    {
        ref byte values = ref Unsafe.Add(ref MemoryMarshal.GetReference(_lookupValues.AsSpan()), (int)code * _componentCount);

        if (_alphaValues == null)
        {
            Unsafe.CopyBlockUnaligned(ref pixel, ref values, (uint)_componentCount);
        }
        else
        {
            uint alpha = _alphaValues[alphaCode];

            for (int component = 0; component < _componentCount; component++)
            {
                uint product = (Unsafe.Add(ref values, component) * alpha) + ByteRounding;
                Unsafe.Add(ref pixel, component) = (byte)((product + (product >> BitsPerByte)) >> BitsPerByte);
            }

            Unsafe.Add(ref pixel, _componentCount) = (byte)alpha;
        }
    }
}
