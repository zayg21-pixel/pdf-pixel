using PdfPixel.Parsing;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NET10_0_OR_GREATER
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Picks and reorders the channels of packed integer samples of 1 to 16 bits or of float samples: each output channel is
/// a copy of the input channel at its index. Every pixel that fits the row is mapped, whatever its length, the padding
/// at its end included.
/// </summary>
public sealed class PdfImageRowChannelMapStep : IPdfImageRowProcessingStep
{
    private const int ByteBitsPerComponent = 8;
    private const int ShortBitsPerComponent = 16;
    private const int FloatBitsPerComponent = 32;
    private const int BitsPerByte = 8;

    private readonly int _inputChannelCount;
    private readonly int[] _inputChannels;
    private readonly int _bitsPerComponent;
#if NET10_0_OR_GREATER
    private readonly int _blockPixelCount;
    private readonly Vector128<byte> _blockIndices;
    private readonly Vector128<byte> _blockMask;
#endif

    /// <summary>
    /// Initializes a step mapping pixels of <paramref name="inputChannelCount"/> channels onto
    /// <paramref name="inputChannels"/>.
    /// </summary>
    /// <param name="inputChannelCount">Number of channels in each input pixel.</param>
    /// <param name="inputChannels">
    /// For each output channel, the index of the input channel it copies; at most <paramref name="inputChannelCount"/>
    /// of them.
    /// </param>
    /// <param name="format">How each sample is stored.</param>
    /// <param name="bitsPerComponent">Bit depth of each sample: 1 to 16 for integers, 32 for floats.</param>
    public PdfImageRowChannelMapStep(int inputChannelCount, int[] inputChannels, PdfImageSampleFormat format, int bitsPerComponent)
    {
        if (inputChannelCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(inputChannelCount), "Input channel count must be positive.");
        }

        if (inputChannels == null || inputChannels.Length == 0 || inputChannels.Length > inputChannelCount)
        {
            throw new ArgumentException("Between one and the input channel count of channels are required.", nameof(inputChannels));
        }

        foreach (int inputChannel in inputChannels)
        {
            if (inputChannel < 0 || inputChannel >= inputChannelCount)
            {
                throw new ArgumentOutOfRangeException(nameof(inputChannels), "Every channel must index an input channel.");
            }
        }

        if (format == PdfImageSampleFormat.Float && bitsPerComponent != FloatBitsPerComponent)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Float samples must be 32 bits per component.");
        }

        if (format == PdfImageSampleFormat.Integer && (bitsPerComponent < 1 || bitsPerComponent > ShortBitsPerComponent))
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Integer samples must be 1 to 16 bits per component.");
        }

        _inputChannelCount = inputChannelCount;
        _inputChannels = inputChannels;
        _bitsPerComponent = bitsPerComponent;

#if NET10_0_OR_GREATER
        // .NET 8 and 9 shuffle by non-constant indices in software, slower than the loop for 16-bit and float samples.
        if (Vector128.IsHardwareAccelerated && bitsPerComponent % BitsPerByte == 0)
        {
            int sampleBytes = bitsPerComponent / BitsPerByte;

            _blockPixelCount = Vector128<byte>.Count / (inputChannelCount * sampleBytes);
            _blockIndices = CreateBlockIndices(inputChannelCount, inputChannels, sampleBytes, _blockPixelCount);
            _blockMask = CreateBlockMask(_blockPixelCount * inputChannels.Length * sampleBytes);
        }
#endif
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength)
        => (int)((((long)GetPixelCount(inputLength) * _inputChannels.Length * _bitsPerComponent) + BitsPerByte - 1) / BitsPerByte);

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
        int pixelCount = GetPixelCount(input.Length);

        if (output.Length < GetOutputLength(input.Length))
        {
            throw new ArgumentException("The output row is shorter than the mapped pixels.", nameof(output));
        }

        ref byte inputReference = ref MemoryMarshal.GetReference(input);
        ref byte outputReference = ref MemoryMarshal.GetReference(output);

#if NET10_0_OR_GREATER
        if (_blockPixelCount > 0)
        {
            int pixelBytes = _inputChannelCount * _bitsPerComponent / BitsPerByte;
            int outputPixelBytes = _inputChannels.Length * _bitsPerComponent / BitsPerByte;
            int mappedCount = MapBlocks(ref inputReference, ref outputReference, pixelCount * pixelBytes, pixelCount * outputPixelBytes);

            inputReference = ref Unsafe.Add(ref inputReference, mappedCount * pixelBytes);
            outputReference = ref Unsafe.Add(ref outputReference, mappedCount * outputPixelBytes);
            pixelCount -= mappedCount;
        }
#endif

        if (_bitsPerComponent == ByteBitsPerComponent)
        {
            Map(ref inputReference, ref outputReference, pixelCount);
        }
        else if (_bitsPerComponent == ShortBitsPerComponent)
        {
            Map(ref Unsafe.As<byte, ushort>(ref inputReference), ref Unsafe.As<byte, ushort>(ref outputReference), pixelCount);
        }
        else if (_bitsPerComponent == FloatBitsPerComponent)
        {
            Map(ref Unsafe.As<byte, uint>(ref inputReference), ref Unsafe.As<byte, uint>(ref outputReference), pixelCount);
        }
        else
        {
            MapBits(input, output, pixelCount);
        }
    }

    private int GetPixelCount(int inputLength) => (int)((long)inputLength * BitsPerByte / (_inputChannelCount * _bitsPerComponent));

#if NET10_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    private int MapBlocks(ref byte input, ref byte output, int inputLength, int outputLength)
    {
        if (inputLength < Vector128<byte>.Count || outputLength < Vector128<byte>.Count)
        {
            return 0;
        }

        Vector128<byte> indices = _blockIndices;
        int inputStep = _blockPixelCount * _inputChannelCount * _bitsPerComponent / BitsPerByte;
        int outputStep = _blockPixelCount * _inputChannels.Length * _bitsPerComponent / BitsPerByte;
        int lastBlock = Math.Min((inputLength - Vector128<byte>.Count) / inputStep, (outputLength - Vector128<byte>.Count) / outputStep);
        Vector128<byte> block = Unsafe.ReadUnaligned<Vector128<byte>>(ref input);

        // Reads the next block before writing: a write can end past its pixels, over unread input when mapping in place.
        for (int blockIndex = 0; blockIndex < lastBlock; blockIndex++)
        {
            input = ref Unsafe.Add(ref input, inputStep);
            Vector128<byte> nextBlock = Unsafe.ReadUnaligned<Vector128<byte>>(ref input);

            Unsafe.WriteUnaligned(ref output, Vector128.Shuffle(block, indices));
            output = ref Unsafe.Add(ref output, outputStep);
            block = nextBlock;
        }

        Vector128<byte> previous = Unsafe.ReadUnaligned<Vector128<byte>>(ref output);
        Unsafe.WriteUnaligned(ref output, Vector128.ConditionalSelect(_blockMask, Vector128.Shuffle(block, indices), previous));

        return (lastBlock + 1) * _blockPixelCount;
    }

    private static Vector128<byte> CreateBlockIndices(int inputChannelCount, int[] inputChannels, int sampleBytes, int pixelCount)
    {
        Span<byte> indices = stackalloc byte[Vector128<byte>.Count];
        int index = 0;

        indices.Clear();

        for (int pixel = 0; pixel < pixelCount; pixel++)
        {
            foreach (int inputChannel in inputChannels)
            {
                for (int sampleByte = 0; sampleByte < sampleBytes; sampleByte++)
                {
                    indices[index] = (byte)((((pixel * inputChannelCount) + inputChannel) * sampleBytes) + sampleByte);
                    index++;
                }
            }
        }

        return Vector128.Create<byte>(indices);
    }

    private static Vector128<byte> CreateBlockMask(int length)
    {
        Span<byte> mask = stackalloc byte[Vector128<byte>.Count];

        mask.Clear();
        mask.Slice(0, length).Fill(byte.MaxValue);

        return Vector128.Create<byte>(mask);
    }
#endif

    /// <summary>
    /// Maps the pixels from the first to the last; each pixel is read before it is written and is never wider than its
    /// input, so the output may start where the input does.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void Map<TSample>(ref TSample input, ref TSample output, int pixelCount)
        where TSample : unmanaged
    {
        int outputChannelCount = _inputChannels.Length;
        ref int inputChannels = ref MemoryMarshal.GetReference(_inputChannels.AsSpan());
        Span<TSample> pixel = stackalloc TSample[_inputChannelCount];
        ref TSample pixelReference = ref MemoryMarshal.GetReference(pixel);
        int inputOffset = 0;
        int outputOffset = 0;

        for (int x = 0; x < pixelCount; x++)
        {
            ref TSample inputPixel = ref Unsafe.Add(ref input, inputOffset);
            ref TSample outputPixel = ref Unsafe.Add(ref output, outputOffset);

            inputOffset += _inputChannelCount;
            outputOffset += outputChannelCount;

            for (int channel = 0; channel < _inputChannelCount; channel++)
            {
                Unsafe.Add(ref pixelReference, channel) = Unsafe.Add(ref inputPixel, channel);
            }

            for (int channel = 0; channel < outputChannelCount; channel++)
            {
                Unsafe.Add(ref outputPixel, channel) = Unsafe.Add(ref pixelReference, Unsafe.Add(ref inputChannels, channel));
            }
        }
    }

    /// <summary>
    /// Maps the pixels of samples that are not whole bytes, from the first to the last. The bits written never pass those
    /// already read, so the output may start where the input does.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void MapBits(in ReadOnlySpan<byte> input, in Span<byte> output, int pixelCount)
    {
        int bitsPerComponent = _bitsPerComponent;
        ReadOnlySpan<int> inputChannels = _inputChannels;
        Span<uint> pixel = stackalloc uint[_inputChannelCount];
        UintBitReaderFixedLength reader = new(input, bitsPerComponent);
        UintBitWriter writer = new(output);

        for (int x = 0; x < pixelCount; x++)
        {
            for (int channel = 0; channel < pixel.Length; channel++)
            {
                pixel[channel] = reader.Read();
            }

            for (int channel = 0; channel < inputChannels.Length; channel++)
            {
                writer.WriteBits(bitsPerComponent, pixel[inputChannels[channel]]);
            }
        }

        writer.Flush();
    }
}
