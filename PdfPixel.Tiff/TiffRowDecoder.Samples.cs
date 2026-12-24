using PdfPixel.Tiff.Decoding;
using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace PdfPixel.Tiff;

public sealed partial class TiffRowDecoder
{
    /// <summary>
    /// Writes the stored samples of every plane as unsigned samples of <see cref="BitsPerComponent"/> bits.
    /// </summary>
    private void NormalizeRow(byte[][] storedRows, in Span<byte> destination)
    {
        destination.Clear();
        int targetBit = 0;

        for (int pixel = 0; pixel < Width; pixel++)
        {
            for (int sample = 0; sample < ComponentCount; sample++)
            {
                int plane = (_planeCount > 1) ? sample : 0;
                int sourceBit = (pixel * _planeBitsPerPixel[plane]) + _sampleBitOffsets[sample];

                if (_isFloat)
                {
                    double floatValue = ReadFloat(storedRows[plane], sourceBit >> 3, _sampleBits[sample]);
                    WriteBits(destination, targetBit, BitsPerComponent, ToUnitRangeSample(floatValue));
                }
                else
                {
                    uint value = ReadBits(storedRows[plane], sourceBit, _sampleBits[sample]) ^ _sampleSignBits[sample];
                    WriteBits(destination, targetBit, BitsPerComponent, (value >> _sampleRightShifts[sample]) << _sampleLeftShifts[sample]);
                }

                targetBit += BitsPerComponent;
            }
        }
    }

    /// <summary>
    /// Writes one row of RGB samples from the chunky YCbCr data units of the loaded chunks.
    /// </summary>
    private void ConvertDataUnitRow(TiffYCbCrConverter converter, int rowInChunk, in Span<byte> destination)
    {
        int lumaPerUnit = _subsamplingHorizontal * _subsamplingVertical;
        int unitBytes = lumaPerUnit + 2;
        int unitRowOffset = (rowInChunk / _subsamplingVertical) * _planeChunkRowBytes[0];
        int lumaRowOffset = (rowInChunk % _subsamplingVertical) * _subsamplingHorizontal;

        for (int column = 0; column < _chunksAcross; column++)
        {
            int left = column * _chunkWidth;
            int pixelCount = Math.Min(_chunkWidth, Width - left);
            byte[] buffer = _chunkBuffers[column];

            for (int pixel = 0; pixel < pixelCount; pixel++)
            {
                int unitOffset = unitRowOffset + ((pixel / _subsamplingHorizontal) * unitBytes);
                byte luma = buffer[unitOffset + lumaRowOffset + (pixel % _subsamplingHorizontal)];

                converter.Convert(luma, buffer[unitOffset + lumaPerUnit], buffer[unitOffset + lumaPerUnit + 1], destination.Slice((left + pixel) * 3, 3));
            }
        }
    }

    private void ConvertRowInPlace(TiffYCbCrConverter converter, in Span<byte> row)
    {
        for (int pixel = 0; pixel < Width; pixel++)
        {
            Span<byte> samples = row.Slice(pixel * 3, 3);
            converter.Convert(samples[0], samples[1], samples[2], samples);
        }
    }

    private static double ReadFloat(byte[] source, int byteOffset, int bits)
    {
        ReadOnlySpan<byte> bytes = source.AsSpan(byteOffset, bits / 8);

        switch (bits)
        {
            case 16:
                {
                    return SmallFloatToDouble(BinaryPrimitives.ReadUInt16BigEndian(bytes), exponentBits: 5, mantissaBits: 10);
                }
            case 24:
                {
                    int value = (bytes[0] << 16) | (bytes[1] << 8) | bytes[2];
                    return SmallFloatToDouble(value, exponentBits: 7, mantissaBits: 16);
                }
            case 32:
                {
                    int singleBits = BinaryPrimitives.ReadInt32BigEndian(bytes);
                    return Unsafe.As<int, float>(ref singleBits);
                }
            default:
                {
                    return BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(bytes));
                }
        }
    }

    /// <summary>
    /// Converts a floating-point value made of a sign bit, <paramref name="exponentBits"/> and
    /// <paramref name="mantissaBits"/>, laid out as in IEEE 754.
    /// </summary>
    private static double SmallFloatToDouble(int value, int exponentBits, int mantissaBits)
    {
        int maximumExponent = (1 << exponentBits) - 1;
        int bias = maximumExponent >> 1;
        int exponent = (value >> mantissaBits) & maximumExponent;
        int mantissa = value & ((1 << mantissaBits) - 1);
        double sign = ((value >> (exponentBits + mantissaBits)) != 0) ? -1 : 1;

        if (exponent == 0)
        {
            return sign * mantissa * Math.Pow(2, 1 - bias - mantissaBits);
        }

        if (exponent == maximumExponent)
        {
            return (mantissa == 0) ? sign * double.PositiveInfinity : double.NaN;
        }

        double significand = 1 + (mantissa / (double)(1 << mantissaBits));
        return sign * significand * Math.Pow(2, exponent - bias);
    }

    /// <summary>
    /// Clamps a floating-point sample to 0 to 1 and scales it to 16 bits; NaN maps to 0.
    /// </summary>
    private static uint ToUnitRangeSample(double value)
    {
        if (!(value > 0))
        {
            return 0;
        }

        if (value >= 1)
        {
            return (uint)MaxFloatOutput;
        }

        return (uint)((value * MaxFloatOutput) + 0.5);
    }

    private static uint ReadBits(byte[] source, int bitOffset, int bitCount)
    {
        int byteIndex = bitOffset >> 3;
        int usedBits = (bitOffset & 7) + bitCount;
        int byteCount = (usedBits + 7) >> 3;

        ulong window = 0;
        for (int index = 0; index < byteCount; index++)
        {
            window = (window << 8) | source[byteIndex + index];
        }

        return (uint)((window >> ((byteCount * 8) - usedBits)) & ((1UL << bitCount) - 1));
    }

    private static void WriteBits(in Span<byte> destination, int bitOffset, int bitCount, uint value)
    {
        int byteIndex = bitOffset >> 3;
        int usedBits = (bitOffset & 7) + bitCount;
        int byteCount = (usedBits + 7) >> 3;
        ulong window = (ulong)value << ((byteCount * 8) - usedBits);

        for (int index = byteCount - 1; index >= 0; index--)
        {
            destination[byteIndex + index] |= (byte)window;
            window >>= 8;
        }
    }
}
