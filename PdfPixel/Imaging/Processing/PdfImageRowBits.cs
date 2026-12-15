using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// Bit operations on rows of packed samples, most significant bit first.
/// </summary>
internal static class PdfImageRowBits
{
    /// <summary>
    /// Copies <paramref name="bitCount"/> bits of <paramref name="source"/> from <paramref name="sourceBit"/> into
    /// <paramref name="destination"/> at <paramref name="destinationBit"/>, keeping the destination's other bits.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void CopyBits(in ReadOnlySpan<byte> source, int sourceBit, in Span<byte> destination, int destinationBit, int bitCount)
    {
        if ((sourceBit & 7) == 0 && (destinationBit & 7) == 0)
        {
            int byteCount = bitCount >> 3;

            source.Slice(sourceBit >> 3, byteCount).CopyTo(destination.Slice(destinationBit >> 3, byteCount));
            sourceBit += byteCount << 3;
            destinationBit += byteCount << 3;
            bitCount -= byteCount << 3;
        }

        while (bitCount > 0)
        {
            int destinationOffset = destinationBit & 7;
            int count = Math.Min(8 - destinationOffset, bitCount);
            int shift = 8 - destinationOffset - count;
            int mask = ((1 << count) - 1) << shift;
            int value = ReadBits(source, sourceBit, count) << shift;
            int destinationByte = destinationBit >> 3;

            destination[destinationByte] = (byte)((destination[destinationByte] & ~mask) | value);
            sourceBit += count;
            destinationBit += count;
            bitCount -= count;
        }
    }

    /// <summary>
    /// Clears <paramref name="bitCount"/> bits of <paramref name="destination"/> from <paramref name="destinationBit"/>,
    /// keeping its other bits.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void ClearBits(in Span<byte> destination, int destinationBit, int bitCount)
    {
        while (bitCount > 0)
        {
            int destinationOffset = destinationBit & 7;
            int count = Math.Min(8 - destinationOffset, bitCount);
            int mask = ((1 << count) - 1) << (8 - destinationOffset - count);
            int destinationByte = destinationBit >> 3;

            destination[destinationByte] = (byte)(destination[destinationByte] & ~mask);
            destinationBit += count;
            bitCount -= count;
        }
    }

    /// <summary>
    /// Complements every bit of <paramref name="row"/>, eight bytes at a time.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public static void InvertBits(in Span<byte> row)
    {
        Span<ulong> words = MemoryMarshal.Cast<byte, ulong>(row);

        for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
        {
            words[wordIndex] = ~words[wordIndex];
        }

        for (int byteIndex = words.Length * sizeof(ulong); byteIndex < row.Length; byteIndex++)
        {
            row[byteIndex] = (byte)~row[byteIndex];
        }
    }

    private static int ReadBits(in ReadOnlySpan<byte> source, int bit, int count)
    {
        int byteIndex = bit >> 3;
        int window = source[byteIndex] << 8;

        if (byteIndex + 1 < source.Length)
        {
            window |= source[byteIndex + 1];
        }

        return (window >> (16 - (bit & 7) - count)) & ((1 << count) - 1);
    }
}
