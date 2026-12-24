using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Decodes JBIG2 halftone region segments (ITU-T T.88 Section 6.6).
/// Halftone regions use patterns from a pattern dictionary to render grayscale images
/// as dithered bi-level bitmaps using a grid of pattern cells.
/// </summary>
internal static class Jbig2HalftoneRegionDecoder
{
    /// <summary>
    /// Decodes a halftone region using the given patterns.
    /// </summary>
    /// <param name="segmentData">Encoded halftone region data (after the region info).</param>
    /// <param name="regionInfo">Region dimensions and position.</param>
    /// <param name="patterns">Available pattern bitmaps from the referred pattern dictionary.</param>
    /// <returns>Decoded region.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static Jbig2HalftoneRegion Decode(
        in ReadOnlySpan<byte> segmentData,
        Jbig2RegionHeader regionInfo,
        Jbig2Bitmap[] patterns)
    {
        if (segmentData.Length < 21 || patterns == null || patterns.Length == 0)
        {
            return new Jbig2HalftoneRegion(regionInfo.Width, regionInfo.Height);
        }

        // Parse halftone region flags (ITU-T T.88 Section 7.4.5.1.1)
        byte flags = segmentData[0];
        bool mmr = (flags & 0x01) != 0;
        int templateId = (flags >> 1) & 0x03;
        bool enableSkip = (flags & 0x08) != 0;

        var combinationOp = (Jbig2CombinationOperator)((flags >> 4) & 0x07);
        var defaultPixel = (byte)((flags >> 7) & 1);

        // Grid dimensions
        int gridWidth = BinaryPrimitives.ReadInt32BigEndian(segmentData.Slice(1, 4));
        int gridHeight = BinaryPrimitives.ReadInt32BigEndian(segmentData.Slice(5, 4));

        // Grid origin (in 1/256 pixel units, signed)
        int gridOffsetX = BinaryPrimitives.ReadInt32BigEndian(segmentData.Slice(9, 4));
        int gridOffsetY = BinaryPrimitives.ReadInt32BigEndian(segmentData.Slice(13, 4));

        // Grid step vectors (in 1/256 pixel units, unsigned 16-bit)
        int gridVectorX = BinaryPrimitives.ReadUInt16BigEndian(segmentData.Slice(17, 2));
        int gridVectorY = BinaryPrimitives.ReadUInt16BigEndian(segmentData.Slice(19, 2));

        const int headerSize = 21;

        if (gridWidth <= 0 || gridHeight <= 0)
        {
            return new Jbig2HalftoneRegion(regionInfo.Width, regionInfo.Height);
        }

        // Sanity check to prevent OOM on corrupt data
        long gridCells = (long)gridWidth * gridHeight;
        if (gridCells > 100_000_000)
        {
            return new Jbig2HalftoneRegion(regionInfo.Width, regionInfo.Height);
        }

        // Determine number of gray-scale bit planes
        int numberOfPatterns = patterns.Length;
        int bitsPerValue = 0;
        int temp = numberOfPatterns - 1;
        while (temp > 0)
        {
            bitsPerValue++;
            temp >>= 1;
        }

        if (bitsPerValue == 0)
        {
            bitsPerValue = 1;
        }

        ReadOnlySpan<byte> codedData = segmentData.Slice(headerSize);
        var grayScaleBitPlanes = new Jbig2Bitmap[bitsPerValue];
        Jbig2HalftoneRegion region = new(
            regionInfo.Width,
            regionInfo.Height,
            defaultPixel,
            combinationOp,
            patterns,
            grayScaleBitPlanes,
            gridWidth,
            gridHeight,
            gridOffsetX,
            gridOffsetY,
            gridVectorX,
            gridVectorY);

        // Decode gray-scale bit planes sequentially (Annex C)
        if (mmr)
        {
            // MMR: planes are in one continuous stream, separated by EOFB codes
            DecodeMmrPlanes(codedData, gridWidth, gridHeight, bitsPerValue, grayScaleBitPlanes);
        }
        else if (enableSkip)
        {
            using Jbig2Bitmap skipBitmap = region.CreateSkipBitmap();
            DecodeArithmeticPlanes(codedData, gridWidth, gridHeight, bitsPerValue, templateId, skipBitmap, grayScaleBitPlanes);
        }
        else
        {
            DecodeArithmeticPlanes(codedData, gridWidth, gridHeight, bitsPerValue, templateId, skipBitmap: null, grayScaleBitPlanes);
        }

        return region;
    }

    /// <summary>
    /// Decodes all bit planes using MMR coding from a single continuous stream.
    /// </summary>
    private static void DecodeMmrPlanes(
        in ReadOnlySpan<byte> data,
        int gridWidth,
        int gridHeight,
        int bitsPerValue,
        Jbig2Bitmap[] planes)
    {
        int offset = 0;

        for (int plane = bitsPerValue - 1; plane >= 0; plane--)
        {
            if (offset >= data.Length)
            {
                planes[plane] = new Jbig2Bitmap(gridWidth, gridHeight);
                continue;
            }

            planes[plane] = Jbig2MmrDecoder.Decode(data.Slice(offset), gridWidth, gridHeight, out int bytesConsumed, Jbig2ArrayAllocator.Instance);
            offset += bytesConsumed;
        }
    }

    /// <summary>
    /// Decodes all bit planes using arithmetic coding with a single sequential decoder.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void DecodeArithmeticPlanes(
        in ReadOnlySpan<byte> data,
        int gridWidth,
        int gridHeight,
        int bitsPerValue,
        int templateId,
        Jbig2Bitmap? skipBitmap,
        Jbig2Bitmap[] planes)
    {
        Jbig2AtPixels atPixels = Jbig2Templates.GetDefaultAtPixels(templateId);
        Jbig2ArithmeticReader decoder = new(data);
        int contextSize = Jbig2Templates.GetContextSize(templateId);
        Jbig2RowTemplate template = Jbig2Templates.BuildGenericTemplate(templateId, atPixels);

        // Contexts are shared across all bit planes (the probability model accumulates).
        // The arithmetic reader is also shared (single continuous stream).
        Span<byte> contexts = new byte[contextSize];

        for (int plane = bitsPerValue - 1; plane >= 0; plane--)
        {
            Jbig2Bitmap bitmap = new(gridWidth, gridHeight);
            Jbig2BitmapSpan pixels = bitmap.GetSpan();

            for (int y = 0; y < gridHeight; y++)
            {
                if (skipBitmap != null)
                {
                    Jbig2RowDecoder.DecodeRowWithSkip(ref decoder, pixels, contexts, y, gridWidth, template, skipBitmap.GetRowReadOnly(y));
                }
                else
                {
                    Jbig2RowDecoder.DecodeRow(ref decoder, pixels, contexts, y, gridWidth, template);
                }
            }

            planes[plane] = bitmap;
        }
    }
}
