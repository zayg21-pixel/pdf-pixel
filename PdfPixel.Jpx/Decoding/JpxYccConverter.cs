using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Converts rows of sYCC samples to RGB (IEC 61966-2-1 Amendment 1), in place.
/// </summary>
internal static class JpxYccConverter
{
    private const float RedFromRedDifference = 1.402f;
    private const float GreenFromBlueDifference = 0.344f;
    private const float GreenFromRedDifference = 0.714f;
    private const float BlueFromBlueDifference = 1.772f;

    /// <summary>
    /// Converts one row: <paramref name="luma"/> becomes red, <paramref name="blueDifference"/> green and
    /// <paramref name="redDifference"/> blue, the differences centered at half the range of
    /// <paramref name="bitsPerComponent"/> bits, each offset truncated and each result clamped to the range.
    /// </summary>
    public static void ConvertRow(in Span<int> luma, in Span<int> blueDifference, in Span<int> redDifference, int bitsPerComponent)
    {
        int offset = 1 << (bitsPerComponent - 1);
        int maximum = (1 << bitsPerComponent) - 1;
        ref int lumaStart = ref MemoryMarshal.GetReference(luma);
        ref int blueDifferenceStart = ref MemoryMarshal.GetReference(blueDifference);
        ref int redDifferenceStart = ref MemoryMarshal.GetReference(redDifference);
        int column = 0;

        if (Vector.IsHardwareAccelerated && luma.Length >= Vector<int>.Count)
        {
            Vector<int> offsetVector = new(offset);
            Vector<int> maximumVector = new(maximum);
            int lastBlock = luma.Length - Vector<int>.Count;

            for (; column <= lastBlock; column += Vector<int>.Count)
            {
                ref Vector<int> lumaVector = ref VectorAt(ref lumaStart, column);
                ref Vector<int> blueDifferenceVector = ref VectorAt(ref blueDifferenceStart, column);
                ref Vector<int> redDifferenceVector = ref VectorAt(ref redDifferenceStart, column);
                Vector<int> lumaSamples = lumaVector;
                Vector<float> blueSamples = Vector.ConvertToSingle(blueDifferenceVector - offsetVector);
                Vector<float> redSamples = Vector.ConvertToSingle(redDifferenceVector - offsetVector);
                Vector<int> redOffset = Vector.ConvertToInt32(redSamples * RedFromRedDifference);
                Vector<int> greenOffset = Vector.ConvertToInt32((blueSamples * GreenFromBlueDifference) + (redSamples * GreenFromRedDifference));
                Vector<int> blueOffset = Vector.ConvertToInt32(blueSamples * BlueFromBlueDifference);

                lumaVector = Vector.Min(Vector.Max(lumaSamples + redOffset, Vector<int>.Zero), maximumVector);
                blueDifferenceVector = Vector.Min(Vector.Max(lumaSamples - greenOffset, Vector<int>.Zero), maximumVector);
                redDifferenceVector = Vector.Min(Vector.Max(lumaSamples + blueOffset, Vector<int>.Zero), maximumVector);
            }
        }

        for (; column < luma.Length; column++)
        {
            ref int lumaSample = ref Unsafe.Add(ref lumaStart, column);
            ref int blueDifferenceSample = ref Unsafe.Add(ref blueDifferenceStart, column);
            ref int redDifferenceSample = ref Unsafe.Add(ref redDifferenceStart, column);
            int lumaValue = lumaSample;
            float blueValue = blueDifferenceSample - offset;
            float redValue = redDifferenceSample - offset;

            lumaSample = Math.Min(Math.Max(lumaValue + (int)(redValue * RedFromRedDifference), 0), maximum);
            blueDifferenceSample = Math.Min(Math.Max(lumaValue - (int)((blueValue * GreenFromBlueDifference) + (redValue * GreenFromRedDifference)), 0), maximum);
            redDifferenceSample = Math.Min(Math.Max(lumaValue + (int)(blueValue * BlueFromBlueDifference), 0), maximum);
        }
    }

    /// <summary>
    /// Views the samples at <paramref name="index"/> from <paramref name="start"/> as one vector.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref Vector<int> VectorAt(ref int start, int index)
        => ref Unsafe.As<int, Vector<int>>(ref Unsafe.Add(ref start, index));
}
