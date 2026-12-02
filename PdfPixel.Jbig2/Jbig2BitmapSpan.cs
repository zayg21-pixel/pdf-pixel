using PdfPixel.Jbig2.Decoding;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jbig2;

/// <summary>
/// The pixels of a <see cref="Jbig2Bitmap"/> over its span, for loops that read or write it pixel by pixel.
/// </summary>
internal readonly ref struct Jbig2BitmapSpan
{
    private interface ICombinationOperation
    {
        byte Apply(byte destination, byte source);
    }

    public Jbig2BitmapSpan(scoped in Span<byte> data, int width, int height, int stride)
    {
        Data = data;
        Width = width;
        Height = height;
        Stride = stride;
    }

    /// <summary>
    /// Gets the packed rows.
    /// </summary>
    public Span<byte> Data { get; }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    public Span<byte> GetRow(int row) => Data.Slice(row * Stride, Stride);

    public ReadOnlySpan<byte> GetRowReadOnly(int row) => Data.Slice(row * Stride, Stride);

    /// <summary>
    /// Returns the <paramref name="count"/> rows from <paramref name="firstRow"/>.
    /// </summary>
    public Jbig2BitmapSpan GetRows(int firstRow, int count) => new(Data.Slice(firstRow * Stride, count * Stride), Width, count, Stride);

    /// <summary>
    /// Returns the pixel at the given coordinates, 0 outside the bitmap.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            return 0;
        }

        int byteIndex = (y * Stride) + (x >> 3);
        int bitIndex = 7 - (x & 7);

        return (Data[byteIndex] >> bitIndex) & 1;
    }

    /// <summary>
    /// Sets the pixel at the given coordinates; does nothing outside the bitmap.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void SetPixel(int x, int y, int value)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
        {
            return;
        }

        int byteIndex = (y * Stride) + (x >> 3);
        int bitIndex = 7 - (x & 7);

        if (value != 0)
        {
            Data[byteIndex] |= (byte)(1 << bitIndex);
        }
        else
        {
            Data[byteIndex] &= (byte)~(1 << bitIndex);
        }
    }

    /// <summary>
    /// Composites <paramref name="source"/> onto these pixels at <paramref name="x"/>,<paramref name="y"/> with
    /// <paramref name="op"/>; the source pixels outside them are dropped.
    /// </summary>
    public void Composite(in Jbig2BitmapSpan source, int x, int y, Jbig2CombinationOperator op)
    {
        switch (op)
        {
            case Jbig2CombinationOperator.Or:
            {
                Composite<OrOperation>(source, x, y);
                break;
            }
            case Jbig2CombinationOperator.And:
            {
                Composite<AndOperation>(source, x, y);
                break;
            }
            case Jbig2CombinationOperator.Xor:
            {
                Composite<XorOperation>(source, x, y);
                break;
            }
            case Jbig2CombinationOperator.Xnor:
            {
                Composite<XnorOperation>(source, x, y);
                break;
            }
            default:
            {
                Composite<ReplaceOperation>(source, x, y);
                break;
            }
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void Composite<TOperation>(in Jbig2BitmapSpan source, int x, int y)
        where TOperation : struct, ICombinationOperation
    {
        TOperation operation = default;

        // Clamp the source range to these pixels.
        int srcYStart = Math.Max(0, -y);
        int srcYEnd = Math.Min(source.Height, Height - y);
        int srcXStart = Math.Max(0, -x);
        int srcXEnd = Math.Min(source.Width, Width - x);

        if (srcXStart >= srcXEnd || srcYStart >= srcYEnd)
        {
            return;
        }

        int dstXStart = x + srcXStart;
        int pixelCount = srcXEnd - srcXStart;

        for (int srcY = srcYStart; srcY < srcYEnd; srcY++)
        {
            ReadOnlySpan<byte> srcRow = source.GetRowReadOnly(srcY);
            ref byte destination = ref Unsafe.Add(ref MemoryMarshal.GetReference(GetRow(y + srcY)), dstXStart >> 3);
            int srcByteIdx = srcXStart >> 3;
            int srcBitOffset = srcXStart & 7;
            int dstBitOffset = dstXStart & 7;

            // Sliding window: the next source bit to consume is always in the MSB (bit 31).
            // windowBits tracks how many valid bits are currently loaded.
            uint window = 0;
            int windowBits = 0;

            // Prime the window and discard the leading srcBitOffset bits.
            while (windowBits <= 24 && srcByteIdx < srcRow.Length)
            {
                window |= (uint)srcRow[srcByteIdx++] << (24 - windowBits);
                windowBits += 8;
            }

            window <<= srcBitOffset;
            windowBits -= srcBitOffset;

            int bitsRemaining = pixelCount;

            while (bitsRemaining > 0)
            {
                // Refill window to keep at least 8 bits available for the next destination byte.
                while (windowBits <= 24 && srcByteIdx < srcRow.Length)
                {
                    window |= (uint)srcRow[srcByteIdx++] << (24 - windowBits);
                    windowBits += 8;
                }

                // Number of bits to write into the current destination byte.
                int bitsThisByte = Math.Min(8 - dstBitOffset, bitsRemaining);

                // Bit mask for the region being written inside the destination byte (MSB-first).
                int mask = ((1 << bitsThisByte) - 1) << (8 - dstBitOffset - bitsThisByte);

                // Extract the top 8 bits of the window and shift them to align with dstBitOffset.
                var srcAligned = (byte)(window >> 24 >> dstBitOffset);

                byte dst = destination;
                byte applied = operation.Apply(dst, srcAligned);

                // Write the operated bits inside the mask; preserve bits outside it.
                destination = (byte)((applied & mask) | (dst & ~mask));

                window <<= bitsThisByte;
                windowBits -= bitsThisByte;
                bitsRemaining -= bitsThisByte;
                destination = ref Unsafe.Add(ref destination, 1);
                dstBitOffset = 0;
            }
        }
    }

    private readonly struct OrOperation : ICombinationOperation
    {
        public byte Apply(byte destination, byte source) => (byte)(destination | source);
    }

    private readonly struct AndOperation : ICombinationOperation
    {
        public byte Apply(byte destination, byte source) => (byte)(destination & source);
    }

    private readonly struct XorOperation : ICombinationOperation
    {
        public byte Apply(byte destination, byte source) => (byte)(destination ^ source);
    }

    private readonly struct XnorOperation : ICombinationOperation
    {
        public byte Apply(byte destination, byte source) => (byte)~(destination ^ source);
    }

    private readonly struct ReplaceOperation : ICombinationOperation
    {
        public byte Apply(byte destination, byte source) => source;
    }
}
