using PdfPixel.Color.Transform;
using PdfPixel.Parsing;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Converts float samples in the range 0 to 1 to packed samples of any bit depth, rounded to nearest and clamped.
/// </summary>
public sealed class PdfImageRowPackStep : IPdfImageRowProcessingStep
{
    private const int BitsPerByte = 8;
    private const int BitsPerShort = 16;
    private const float RoundingOffset = 0.5f;

    private readonly int _bitsPerComponent;
    private readonly float _scale;

    /// <summary>
    /// Initializes a step packing as many samples as fit both rows.
    /// </summary>
    /// <param name="bitsPerComponent">Bit depth of each output sample.</param>
    public PdfImageRowPackStep(int bitsPerComponent)
    {
        if (bitsPerComponent < 1 || bitsPerComponent > BitsPerShort)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Bits per component must be 1 to 16.");
        }

        _bitsPerComponent = bitsPerComponent;
        _scale = (1u << bitsPerComponent) - 1u;
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => PdfPackedSamples.GetRowLength(inputLength / sizeof(float), _bitsPerComponent);

    /// <inheritdoc />
    public PdfImageOutputRow GetOutputRow(int inputRowIndex) => new(inputRowIndex, hasNextRow: false);

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output, int inputRowIndex) => Process(input, output);

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Process(ReadOnlySpan<byte> input, Span<byte> output)
    {
        ReadOnlySpan<float> source = MemoryMarshal.Cast<byte, float>(input);
        source = source.Slice(0, (int)Math.Min(source.Length, (long)output.Length * BitsPerByte / _bitsPerComponent));

        if (_bitsPerComponent == BitsPerByte)
        {
            PackBytes(source, output);
        }
        else if (_bitsPerComponent == BitsPerShort)
        {
            PackShorts(source, output);
        }
        else
        {
            PackBits(source, output);
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void PackBytes(in ReadOnlySpan<float> source, in Span<byte> output)
    {
        ref float sourceReference = ref MemoryMarshal.GetReference(source);
        ref byte destinationReference = ref MemoryMarshal.GetReference(output);
        int sampleCount = source.Length;
        int sampleIndex = 0;

        if (Vector.IsHardwareAccelerated && sampleCount >= Vector<byte>.Count)
        {
            Vector<float> scale = new(_scale);
            int floatCount = Vector<float>.Count;
            int lastBlock = sampleCount - Vector<byte>.Count;

            for (; sampleIndex <= lastBlock; sampleIndex += Vector<byte>.Count)
            {
                Vector<uint> first = ToCodes(ref Unsafe.Add(ref sourceReference, sampleIndex), in scale);
                Vector<uint> second = ToCodes(ref Unsafe.Add(ref sourceReference, sampleIndex + floatCount), in scale);
                Vector<uint> third = ToCodes(ref Unsafe.Add(ref sourceReference, sampleIndex + (floatCount * 2)), in scale);
                Vector<uint> fourth = ToCodes(ref Unsafe.Add(ref sourceReference, sampleIndex + (floatCount * 3)), in scale);

                Vector<byte> bytes = Vector.Narrow(Vector.Narrow(first, second), Vector.Narrow(third, fourth));
                Unsafe.WriteUnaligned(ref Unsafe.Add(ref destinationReference, sampleIndex), bytes);
            }
        }

        for (; sampleIndex < sampleCount; sampleIndex++)
        {
            Unsafe.Add(ref destinationReference, sampleIndex) = (byte)ToCode(Unsafe.Add(ref sourceReference, sampleIndex), _scale);
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void PackShorts(in ReadOnlySpan<float> source, in Span<byte> output)
    {
        ref float sourceReference = ref MemoryMarshal.GetReference(source);
        ref byte destinationReference = ref MemoryMarshal.GetReference(output);

        for (int sampleIndex = 0; sampleIndex < source.Length; sampleIndex++)
        {
            PdfPackedSamples.WriteShort(ref destinationReference, sampleIndex, (ushort)ToCode(Unsafe.Add(ref sourceReference, sampleIndex), _scale));
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void PackBits(in ReadOnlySpan<float> source, in Span<byte> output)
    {
        UintBitWriter writer = new(output);
        ref float sourceReference = ref MemoryMarshal.GetReference(source);

        for (int sampleIndex = 0; sampleIndex < source.Length; sampleIndex++)
        {
            writer.WriteBits(_bitsPerComponent, ToCode(Unsafe.Add(ref sourceReference, sampleIndex), _scale));
        }

        writer.Flush();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint ToCode(float sample, float scale) => (uint)Math.Min(Math.Max((sample * scale) + RoundingOffset, 0f), scale);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<uint> ToCodes(ref float source, ref readonly Vector<float> scale)
    {
        Vector<float> samples = Unsafe.ReadUnaligned<Vector<float>>(ref Unsafe.As<float, byte>(ref source));
        Vector<float> minimum = Vector<float>.Zero;
        Vector<float> scaled = (samples * scale) + new Vector<float>(RoundingOffset);
        Vector<float> clamped = ColorVectorUtilities.Clamp(in scaled, in minimum, in scale);

        return Vector.AsVectorUInt32(ColorVectorUtilities.ToInt32(in clamped));
    }
}
