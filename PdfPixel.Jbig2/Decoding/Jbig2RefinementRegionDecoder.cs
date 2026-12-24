using System;
using System.Runtime.CompilerServices;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Decodes JBIG2 generic refinement region segments (ITU-T T.88 Section 6.3).
/// Refinement regions refine a reference bitmap (from a previous decode) using
/// template-based arithmetic coding with pixels from both the current and reference bitmaps.
/// Context label layout follows the specification (LSB-first, ITU-T T.88 Tables 12A/12B).
/// </summary>
internal static class Jbig2RefinementRegionDecoder
{
    /// <summary>
    /// Decodes a refinement region where <paramref name="data"/> begins with the flags byte
    /// (ITU-T T.88 Section 7.4.7.2), followed by optional AT pixel bytes, then the coded bitstream.
    /// Use this overload for standalone refinement region segments.
    /// </summary>
    /// <param name="data">Flags byte, optional AT pixels, then encoded refinement data.</param>
    /// <param name="regionHeader">Region header carrying dimensions and placement metadata.</param>
    /// <param name="reference">Reference bitmap to refine.</param>
    /// <param name="referenceOffsetX">X offset of reference bitmap relative to output.</param>
    /// <param name="referenceOffsetY">Y offset of reference bitmap relative to output.</param>
    /// <param name="allocator">Allocator of the bitmap's memory.</param>
    /// <returns>Refined bitmap.</returns>
    public static Jbig2Bitmap Decode(
        in ReadOnlySpan<byte> data,
        Jbig2RegionHeader regionHeader,
        Jbig2Bitmap? reference,
        int referenceOffsetX,
        int referenceOffsetY,
        IJbig2MemoryAllocator allocator)
    {
        if (data.IsEmpty)
        {
            throw new InvalidOperationException("JBIG2 refinement region data too short: missing flags byte.");
        }

        Jbig2RefinementRegionFlags flags = new(data[0]);
        Jbig2AtPixels atPixels = Jbig2SegmentParser.ReadAtPixelPairs(data.Slice(1), flags.AtPixelCount);
        Jbig2Bitmap bitmap = new(regionHeader.Width, regionHeader.Height, allocator);

        if (reference == null)
        {
            return bitmap;
        }

        try
        {
            using Jbig2RegionBand band = new(bitmap);
            DecodeSegmentRegion(data, flags, atPixels, band, regionHeader.Height, reference, referenceOffsetX, referenceOffsetY);
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }

        return bitmap;
    }

    /// <summary>
    /// Decodes an immediate refinement region onto <paramref name="target"/> at the region's position with its
    /// combination operator, a band of rows at a time; <paramref name="reference"/> may be the target itself.
    /// </summary>
    /// <param name="data">Flags byte, optional AT pixels, then encoded refinement data.</param>
    /// <param name="regionHeader">Region header carrying dimensions and placement metadata.</param>
    /// <param name="target">The page the region is composited onto.</param>
    /// <param name="reference">Reference bitmap to refine.</param>
    /// <param name="referenceOffsetX">X offset of reference bitmap relative to output.</param>
    /// <param name="referenceOffsetY">Y offset of reference bitmap relative to output.</param>
    /// <param name="allocator">Allocator of the band's memory.</param>
    public static void Decode(
        in ReadOnlySpan<byte> data,
        Jbig2RegionHeader regionHeader,
        Jbig2Bitmap target,
        Jbig2Bitmap reference,
        int referenceOffsetX,
        int referenceOffsetY,
        IJbig2MemoryAllocator allocator)
    {
        if (data.IsEmpty)
        {
            throw new InvalidOperationException("JBIG2 refinement region data too short: missing flags byte.");
        }

        Jbig2RefinementRegionFlags flags = new(data[0]);
        Jbig2AtPixels atPixels = Jbig2SegmentParser.ReadAtPixelPairs(data.Slice(1), flags.AtPixelCount);

        // The template reads the region row above and, when the reference is the target, the reference rows above the
        // reference pixel, which must not be composited yet.
        int contextRows = 1;
        int referenceRowsAbove = 1;

        if (flags.TemplateId == 0)
        {
            contextRows = Math.Max(1, -atPixels.AtY[0]);
            referenceRowsAbove = Math.Max(1, -atPixels.AtY[1]);
        }

        int flushLag = 0;

        if (reference == target)
        {
            flushLag = referenceRowsAbove;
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
            flushLag,
            allocator);

        DecodeSegmentRegion(data, flags, atPixels, band, regionHeader.Height, reference, referenceOffsetX, referenceOffsetY);
        band.Finish();
    }

    /// <summary>
    /// Decodes a refinement bitmap using an existing arithmetic decoder and a shared context.
    /// Used for inline refinement within text regions and symbol dictionaries.
    /// </summary>
    /// <param name="decoder">The active arithmetic decoder.</param>
    /// <param name="context">Arithmetic context owning the GR array, refinement template, and refinement row template.</param>
    /// <param name="width">Output bitmap width.</param>
    /// <param name="height">Output bitmap height.</param>
    /// <param name="reference">Reference bitmap to refine.</param>
    /// <param name="referenceOffsetX">X offset of reference within the output bitmap.</param>
    /// <param name="referenceOffsetY">Y offset of reference within the output bitmap.</param>
    public static Jbig2Bitmap DecodeInline(
        ref Jbig2ArithmeticReader decoder,
        Jbig2ArithmeticContext context,
        int width,
        int height,
        Jbig2Bitmap reference,
        int referenceOffsetX,
        int referenceOffsetY)
    {
        Jbig2Bitmap bitmap = new(width, height);
        using Jbig2RegionBand band = new(bitmap);
        Span<byte> contexts = context.Gr;

        DecodeRegion(
            ref decoder,
            band,
            contexts,
            height,
            context.RefinementTemplate,
            reference.GetSpan(),
            referenceOffsetX,
            referenceOffsetY,
            context.RefinementRowTemplate,
            prediction: false);

        return bitmap;
    }

    /// <summary>
    /// Decodes the coded data of a refinement region segment, after its flags byte and AT pixels, into
    /// <paramref name="band"/>.
    /// </summary>
    private static void DecodeSegmentRegion(
        in ReadOnlySpan<byte> data,
        in Jbig2RefinementRegionFlags flags,
        in Jbig2AtPixels atPixels,
        Jbig2RegionBand band,
        int height,
        Jbig2Bitmap reference,
        int referenceOffsetX,
        int referenceOffsetY)
    {
        Jbig2ArithmeticReader decoder = new(data.Slice(1 + (flags.AtPixelCount * 2)));

        int contextSize = (flags.TemplateId == 0) ? 1 << 13 : 1 << 10;
        Span<byte> contexts = new byte[contextSize];

        DecodeRegion(
            ref decoder,
            band,
            contexts,
            height,
            flags.TemplateId,
            reference.GetSpan(),
            referenceOffsetX,
            referenceOffsetY,
            Jbig2Templates.BuildRefinementTemplate(flags.TemplateId, atPixels.AtX, atPixels.AtY),
            flags.TypicalPrediction);
    }

    /// <summary>
    /// Core refinement region decode loop, shared by standalone and inline paths.
    /// Implements ITU-T T.88 Section 6.3.5 with optional TPGRON (Section 6.3.5.6).
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void DecodeRegion(
        ref Jbig2ArithmeticReader decoder,
        Jbig2RegionBand band,
        in Span<byte> contexts,
        int height,
        int templateId,
        in Jbig2BitmapSpan reference,
        int refDx,
        int refDy,
        Jbig2RowTemplate rowTemplate,
        bool prediction)
    {
        Jbig2BitmapSpan bitmap = band.GetSpan();

        // TPGRON start context (ITU-T T.88 Table 13):
        // Context with only the reference center pixel (rx, ry) bit set:
        // template 0 → bit 8 = 0x0100, template 1 → bit 7 = 0x0080
        int tpgronContext = (templateId == 0) ? 0x0100 : 0x0080;
        int ltp = 0;

        for (int y = 0; y < height; y++)
        {
            if (prediction)
            {
                int sltp = decoder.DecodeBit(ref contexts[tpgronContext]);
                ltp ^= sltp;
            }

            int row = band.NextRows(1);

            // The band's row holds region row y: the reference row stays y - refDy.
            Jbig2RowDecoder.DecodeRefinementRow(
                ref decoder,
                bitmap,
                contexts,
                row,
                bitmap.Width,
                rowTemplate,
                reference,
                refDx,
                refDy + row - y,
                usePrediction: ltp != 0);
        }
    }
}
