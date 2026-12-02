using PdfPixel.Jpx;
using PdfPixel.Jpx.Decoding;
using System;
using System.Runtime.CompilerServices;
using Xunit;

namespace PdfPixel.Tests.Imaging.Jpx;

/// <summary>
/// Exercises the reversible 5-3 inverse DWT directly. Every JPX asset in the suite uses the
/// irreversible 9-7 kernel, so nothing else reaches this code path.
/// </summary>
public class JpxInverseDwt53Tests
{
    // Sqcd: no quantization (reversible) with two guard bits, per ITU-T T.800 Table A.28.
    private const byte ReversibleStyle = 2 << 5;

    private const int PrimeLevels = 73856093;
    private const int PrimeOriginX = 19349663;
    private const int PrimeOriginY = 83492791;
    private const int PrimeWidth = 15485863;

    /// <summary>
    /// Runs the transform over a spread of tile origins, sizes and decomposition depths, so
    /// both sample parities and the odd-size boundary cases are covered, and pins a digest of
    /// every reconstructed sample.
    /// </summary>
    [Fact]
    public void Transform_ReconstructsExpectedSamples()
    {
        ulong digest = 1469598103934665603UL;

        foreach (int levels in new[] { 1, 2, 3 })
        {
            foreach (int originX in new[] { 0, 1 })
            {
                foreach (int originY in new[] { 0, 1 })
                {
                    foreach (int width in new[] { 1, 2, 5, 16, 37 })
                    {
                        foreach (int height in new[] { 1, 3, 8, 29 })
                        {
                            digest = Accumulate(digest, Reconstruct(levels, originX, originY, width, height));
                        }
                    }
                }
            }
        }

        Assert.Equal(0xC4B56F3364EC106BUL, digest);
    }

    /// <summary>
    /// A transform of a single-sample component is the degenerate case of the lifting steps
    /// and must pass the dequantized coefficient through unchanged.
    /// </summary>
    [Fact]
    public void Transform_SingleSample_PassesCoefficientThrough()
    {
        JpxQuantization quantization = CreateQuantization();
        JpxSubbandData subbands = new(1);
        using JpxScratchBuffer samples = new(JpxArrayAllocator.Instance);
        using JpxScratchBuffer scratch = new(JpxArrayAllocator.Instance);
        subbands.Reset(new JpxRectangle(0, 0, 1, 1), samples);
        subbands.Samples[0] = 1 << 30;

        JpxInverseDwt53 transform = new(quantization);
        transform.Transform(subbands, scratch);

        int expected = JpxDequantizer.DequantizeReversible(1 << 30, JpxDequantizer.ComputeReversibleShift(quantization, 0));
        Assert.Equal(expected, subbands.Samples[0]);
    }

    private static int[] Reconstruct(int levels, int originX, int originY, int width, int height)
    {
        JpxSubbandData subbands = new(levels);
        using JpxScratchBuffer samples = new(JpxArrayAllocator.Instance);
        using JpxScratchBuffer scratch = new(JpxArrayAllocator.Instance);
        subbands.Reset(new JpxRectangle(originX, originY, width, height), samples);

        // Deterministic pseudo-random sign-magnitude coefficients, as the Tier-1 decoder emits.
        uint state = (uint)((levels * PrimeLevels) + (originX * PrimeOriginX) + (originY * PrimeOriginY) + (width * PrimeWidth) + height);
        Fill(subbands, 0, subbands.LLWidth, subbands.LLHeight, ref state);

        for (int level = 0; level < levels; level++)
        {
            Fill(subbands, level, JpxSubbandType.HL, ref state);
            Fill(subbands, level, JpxSubbandType.LH, ref state);
            Fill(subbands, level, JpxSubbandType.HH, ref state);
        }

        JpxInverseDwt53 transform = new(CreateQuantization());
        transform.Transform(subbands, scratch);

        return subbands.Samples.ToArray();
    }

    private static void Fill(JpxSubbandData subbands, int level, JpxSubbandType type, ref uint state)
        => Fill(subbands, subbands.GetOffset(level, type), subbands.GetWidth(level, type), subbands.GetHeight(level, type), ref state);

    private static void Fill(JpxSubbandData subbands, int offset, int width, int height, ref uint state)
    {
        Span<int> samples = subbands.Samples;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;

                // Magnitude in the upper bits, as Tier-1 leaves it, plus an independent sign bit.
                samples[offset + (y * subbands.Stride) + x] = (int)((state & 0x7FFFFFFF) | ((state & 1) << 31));
            }
        }
    }

    private static JpxQuantization CreateQuantization()
    {
        JpxQuantization quantization = new()
        {
            Style = ReversibleStyle,
            StepSizes = new ushort[] { 8 << 11, 9 << 11, 9 << 11, 10 << 11, 9 << 11, 9 << 11, 10 << 11, 9 << 11, 9 << 11, 10 << 11 },
        };

        return quantization;
    }

    private static ulong Accumulate(ulong digest, int[] samples)
    {
        foreach (int sample in samples)
        {
            uint value = (uint)sample;

            for (int byteIndex = 0; byteIndex < 4; byteIndex++)
            {
                digest = (digest ^ ((value >> (byteIndex * 8)) & 0xFF)) * 1099511628211UL;
            }
        }

        return digest;
    }
}
