using PdfPixel.Jbig2.Parsing;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Decodes generic regions using arithmetic or MMR coding (ITU-T T.88 Section 6.2).
/// </summary>
internal static class Jbig2GenericRegionDecoder
{
    /// <summary>
    /// Decodes a generic region bitmap where <paramref name="data"/> begins with the flags byte
    /// (ITU-T T.88 Section 7.4.6.2) followed by the coded bitstream.
    /// Use this overload for generic region segments where the flags byte is part of the stream.
    /// </summary>
    /// <param name="data">Flags byte followed by encoded data.</param>
    /// <param name="regionHeader">Region header carrying dimensions and placement metadata.</param>
    /// <param name="observer">Execution observer for long-running operations.</param>
    /// <param name="allocator">Allocator of the bitmap's memory.</param>
    /// <returns>Decoded bitmap.</returns>
    internal static Jbig2Bitmap Decode(in ReadOnlySpan<byte> data, Jbig2RegionHeader regionHeader, IJbig2ExecutionObserver? observer, IJbig2MemoryAllocator allocator)
    {
        if (data.IsEmpty)
        {
            throw new InvalidOperationException("JBIG2 generic region data too short: missing flags byte.");
        }

        Jbig2GenericRegionFlags flags = new(data[0]);
        return Decode(flags, data.Slice(1), regionHeader.Width, regionHeader.Height, observer, allocator);
    }

    /// <summary>
    /// Decodes an immediate generic region onto <paramref name="target"/> at the region's position with its combination
    /// operator, a band of rows at a time.
    /// </summary>
    /// <param name="data">Region segment data after the region header (flags byte + coded data).</param>
    /// <param name="regionHeader">Parsed region segment header.</param>
    /// <param name="target">The page the region is composited onto.</param>
    /// <param name="observer">Execution observer for long-running operations.</param>
    /// <param name="allocator">Allocator of the band's memory.</param>
    internal static void Decode(
        in ReadOnlySpan<byte> data,
        Jbig2RegionHeader regionHeader,
        Jbig2Bitmap target,
        IJbig2ExecutionObserver? observer,
        IJbig2MemoryAllocator allocator)
    {
        if (data.IsEmpty)
        {
            throw new InvalidOperationException("JBIG2 generic region data too short: missing flags byte.");
        }

        Jbig2GenericRegionFlags flags = new(data[0]);
        ReadOnlySpan<byte> codedData = data.Slice(1);

        int atCount = 0;
        Jbig2AtPixels atPixels = default;
        int contextRows = 0;

        if (!flags.UseMmr)
        {
            atCount = Jbig2Templates.AtPixelCount(flags.TemplateId);
            atPixels = Jbig2SegmentParser.ReadAtPixelPairs(codedData, atCount);
            contextRows = GetContextRows(atPixels);
        }

        using Jbig2RegionBand band = new(
            target,
            regionHeader.X,
            regionHeader.Y,
            regionHeader.CombinationOperator,
            regionHeader.Width,
            regionHeader.Height,
            defaultPixel: 0,
            contextRows,
            flushLag: 0,
            allocator);

        if (flags.UseMmr)
        {
            Jbig2MmrDecoder.Decode(codedData, band, regionHeader.Height, observer);
        }
        else
        {
            DecodeArithmeticRows(flags.TemplateId, flags.TypicalPrediction, codedData.Slice(atCount * 2), band, regionHeader.Height, atPixels, observer);
        }

        band.Finish();
    }

    /// <summary>
    /// Decodes a generic region bitmap using pre-parsed flags and a coded data slice.
    /// Use this overload when the flags byte originates from a different header (e.g. pattern dictionary,
    /// halftone region) and the coded data is already separated from it.
    /// </summary>
    /// <param name="flags">Pre-parsed generic region flags.</param>
    /// <param name="codedData">Encoded data (AT bytes + bitstream for arithmetic; raw bitstream for MMR).</param>
    /// <param name="width">Region width in pixels.</param>
    /// <param name="height">Region height in pixels.</param>
    /// <param name="observer">Execution observer for long-running operations.</param>
    /// <param name="allocator">Allocator of the bitmap's memory.</param>
    /// <returns>Decoded bitmap.</returns>
    internal static Jbig2Bitmap Decode(in Jbig2GenericRegionFlags flags, in ReadOnlySpan<byte> codedData, int width, int height, IJbig2ExecutionObserver? observer, IJbig2MemoryAllocator allocator)
    {
        if (flags.UseMmr)
        {
            return Jbig2MmrDecoder.Decode(codedData, width, height, out _, allocator, observer);
        }

        int atCount = Jbig2Templates.AtPixelCount(flags.TemplateId);
        Jbig2AtPixels atPixels = Jbig2SegmentParser.ReadAtPixelPairs(codedData, atCount);
        int offset = atCount * 2;

        return DecodeArithmeticWithAt(flags.TemplateId, flags.TypicalPrediction, codedData.Slice(offset), width, height, atPixels, observer, allocator);
    }

    /// <summary>
    /// Decodes a generic region bitmap with explicitly supplied AT pixels.
    /// Use this overload when AT pixel values are known from the segment header rather than
    /// being embedded at the front of the coded data (e.g. pattern dictionary segments,
    /// ITU-T T.88 Section 7.4.4.1.2).
    /// </summary>
    /// <param name="flags">Pre-parsed generic region flags.</param>
    /// <param name="codedData">Encoded bitstream (no leading AT bytes).</param>
    /// <param name="width">Region width in pixels.</param>
    /// <param name="height">Region height in pixels.</param>
    /// <param name="atPixels">Adaptive template pixel offsets.</param>
    /// <returns>Decoded bitmap.</returns>
    internal static Jbig2Bitmap DecodeWithAt(
        in Jbig2GenericRegionFlags flags,
        in ReadOnlySpan<byte> codedData,
        int width,
        int height,
        in Jbig2AtPixels atPixels)
    {
        if (flags.UseMmr)
        {
            return Jbig2MmrDecoder.Decode(codedData, width, height, out _, Jbig2ArrayAllocator.Instance);
        }

        return DecodeArithmeticWithAt(flags.TemplateId, flags.TypicalPrediction, codedData, width, height, atPixels, observer: null, Jbig2ArrayAllocator.Instance);
    }

    /// <summary>
    /// Core arithmetic generic region decode using the supplied AT pixel values and coded data.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static Jbig2Bitmap DecodeArithmeticWithAt(
        int templateId,
        bool typicalPrediction,
        in ReadOnlySpan<byte> codedData,
        int width,
        int height,
        in Jbig2AtPixels atPixels,
        IJbig2ExecutionObserver? observer,
        IJbig2MemoryAllocator allocator)
    {
        Jbig2Bitmap bitmap = new(width, height, allocator);

        try
        {
            using Jbig2RegionBand band = new(bitmap);
            DecodeArithmeticRows(templateId, typicalPrediction, codedData, band, height, atPixels, observer);
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }

        return bitmap;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void DecodeArithmeticRows(
        int templateId,
        bool typicalPrediction,
        in ReadOnlySpan<byte> codedData,
        Jbig2RegionBand band,
        int height,
        in Jbig2AtPixels atPixels,
        IJbig2ExecutionObserver? observer)
    {
        Jbig2BitmapSpan bitmap = band.GetSpan();
        int width = bitmap.Width;
        scoped var decoder = new Jbig2ArithmeticReader(codedData);

        int contextSize = Jbig2Templates.GetContextSize(templateId);
        scoped Span<byte> contexts = stackalloc byte[contextSize];
        var ltp = false;

        Jbig2RowTemplate template = Jbig2Templates.BuildGenericTemplate(templateId, atPixels);

        // Pseudo-pixel context for TPGDON (ITU-T T.88 Table 6)
        int pseudoPixelContext = templateId switch
        {
            0 => 0x9b25,
            1 => 0x0795,
            2 => 0x00e5,
            3 => 0x0195,
            _ => 0x9b25
        };

        for (int row = 0; row < height; row++)
        {
            observer?.Notify();
            int y = band.NextRows(1);

            if (typicalPrediction)
            {
                int tpBit = decoder.DecodeBit(ref contexts[pseudoPixelContext]);
                ltp ^= (tpBit == 1);

                if (ltp)
                {
                    if (y > 0)
                    {
                        bitmap.GetRow(y - 1).CopyTo(bitmap.GetRow(y));
                    }

                    continue;
                }
            }

            Jbig2RowDecoder.DecodeRow(ref decoder, bitmap, contexts, y, width, template);
        }
    }

    /// <summary>
    /// Returns the rows above a row the templates read: two, or more when an AT pixel reaches further up.
    /// </summary>
    private static int GetContextRows(in Jbig2AtPixels atPixels)
    {
        int contextRows = 2;

        foreach (sbyte atY in atPixels.AtY)
        {
            contextRows = Math.Max(contextRows, -atY);
        }

        return contextRows;
    }
}
