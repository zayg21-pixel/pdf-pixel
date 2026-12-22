using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Row-level decode logic shared by JBIG2 generic, refinement and halftone regions: builds the
/// context label of each pixel from its template, decodes one bit and sets the pixel.
/// Template data and building logic lives in <see cref="Jbig2Templates"/>.
/// </summary>
internal static class Jbig2RowDecoder
{
    /// <summary>
    /// Pixels a default template 0 window keeps from one byte to the next: the last 4 decoded (bits 0–3),
    /// 11 of the row above (bits 20–30) and 10 of the row two above (bits 47–56).
    /// </summary>
    private const ulong DefaultTemplate0WindowMask = 0x01FF_8000_7FF0_000Ful;

    /// <summary>
    /// Multiplier that copies a value into four 16-bit lanes, shifted left by the number of the lane.
    /// </summary>
    private const ulong ShiftedLanes = 0x0008_0004_0002_0001ul;

    /// <summary>
    /// Multiplier that copies a value into four 16-bit lanes.
    /// </summary>
    private const ulong EqualLanes = 0x0001_0001_0001_0001ul;

    /// <summary>
    /// Decodes one row of a generic region.
    /// </summary>
    public static void DecodeRow(
        ref Jbig2ArithmeticReader decoder,
        in Jbig2BitmapSpan bitmap,
        in Span<byte> contexts,
        int y,
        int width,
        Jbig2RowTemplate template)
    {
        if (template.IsDefaultTemplate0)
        {
            DecodeDefaultTemplate0Row(ref decoder, bitmap, contexts, y, width);
            return;
        }

        DecodeTemplateRow(
            ref decoder,
            bitmap,
            contexts,
            y,
            width,
            template,
            reference: default,
            refDx: 0,
            refDy: 0,
            usePrediction: false,
            skipRow: default);
    }

    /// <summary>
    /// Decodes one row of a generic region, leaving the pixels set in <paramref name="skipRow"/> at 0
    /// without decoding them.
    /// </summary>
    public static void DecodeRowWithSkip(
        ref Jbig2ArithmeticReader decoder,
        in Jbig2BitmapSpan bitmap,
        in Span<byte> contexts,
        int y,
        int width,
        Jbig2RowTemplate template,
        in ReadOnlySpan<byte> skipRow)
    {
        DecodeTemplateRow(
            ref decoder,
            bitmap,
            contexts,
            y,
            width,
            template,
            reference: default,
            refDx: 0,
            refDy: 0,
            usePrediction: false,
            skipRow);
    }

    /// <summary>
    /// Decodes one row of a refinement region. The reference pixel of (x, y) is
    /// (x - <paramref name="refDx"/>, y - <paramref name="refDy"/>). When <paramref name="usePrediction"/> is set,
    /// a pixel whose 3x3 reference neighborhood is uniform takes the reference value without decoding
    /// (ITU-T T.88 Section 6.3.5.6).
    /// </summary>
    public static void DecodeRefinementRow(
        ref Jbig2ArithmeticReader decoder,
        in Jbig2BitmapSpan bitmap,
        in Span<byte> contexts,
        int y,
        int width,
        Jbig2RowTemplate template,
        in Jbig2BitmapSpan reference,
        int refDx,
        int refDy,
        bool usePrediction)
    {
        DecodeTemplateRow(
            ref decoder,
            bitmap,
            contexts,
            y,
            width,
            template,
            reference,
            refDx,
            refDy,
            usePrediction,
            skipRow: default);
    }

    /// <summary>
    /// Decodes one row of a generic region using template 0 with the default AT pixels
    /// (3, -1), (-3, -1), (2, -2) and (-2, -2).
    /// The decoded pixels and the two rows above share one 64-bit window that shifts left by one pixel per decoded bit.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void DecodeDefaultTemplate0Row(
        ref Jbig2ArithmeticReader decoder,
        in Jbig2BitmapSpan bitmap,
        in Span<byte> contexts,
        int y,
        int width)
    {
        int stride = bitmap.Stride;
        ref byte dataRef = ref MemoryMarshal.GetReference(bitmap.Data);
        ref byte contextRef = ref MemoryMarshal.GetReference(contexts);

        int rowOffset = y * stride;
        int line1Offset = rowOffset - stride;
        int line2Offset = line1Offset - stride;
        bool hasLine1 = y > 0;
        bool hasLine2 = y > 1;
        int byteCount = (width + 7) >> 3;

        // At the first pixel x of a byte, bits 0–3 hold the last decoded pixels, the most recent at bit 0,
        // pixel x of the row above is at bit 27 and pixel x of the row two above at bit 54.
        ulong window = 0;

        for (int byteIndex = 0; byteIndex < 2 && byteIndex < byteCount; byteIndex++)
        {
            window <<= 8;

            if (hasLine1)
            {
                window |= (ulong)Unsafe.Add(ref dataRef, line1Offset + byteIndex) << 12;
            }

            if (hasLine2)
            {
                window |= (ulong)Unsafe.Add(ref dataRef, line2Offset + byteIndex) << 39;
            }
        }

        if (byteCount == 1)
        {
            window <<= 8;
        }

        Jbig2ArithmeticRegisters registers = decoder.Registers;

        for (int byteIndex = 0; byteIndex < byteCount; byteIndex++)
        {
            int bitCount = Math.Min(8, width - (byteIndex << 3));

            for (int remainingBits = bitCount; remainingBits != 0; remainingBits--)
            {
                uint context = ((uint)window & 0x000F)
                    | ((uint)(window >> 20) & 0x07F0)
                    | ((uint)(window >> 41) & 0xF800);

                int bit = decoder.DecodeBit(ref Unsafe.Add(ref contextRef, (int)context), ref registers);
                window <<= 1;

                // A predicted branch lets the next context start before this bit is known
                if (bit != 0)
                {
                    window |= 1;
                }
            }

            Unsafe.Add(ref dataRef, rowOffset + byteIndex) = (byte)(window << (8 - bitCount));

            // Keep the pixels the next contexts read, so that no row shifts into the next one
            window &= DefaultTemplate0WindowMask;
            int nextByteIndex = byteIndex + 2;

            if (nextByteIndex < byteCount)
            {
                if (hasLine1)
                {
                    window |= (ulong)Unsafe.Add(ref dataRef, line1Offset + nextByteIndex) << 12;
                }

                if (hasLine2)
                {
                    window |= (ulong)Unsafe.Add(ref dataRef, line2Offset + nextByteIndex) << 39;
                }
            }
        }

        decoder.Registers = registers;
    }

    /// <summary>
    /// Decodes one row of any template, 8 pixels at a time. The template pixels known before the 8 pixels
    /// are decoded go into the contexts of all 8 at once; the last decoded pixels are added one by one.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static void DecodeTemplateRow(
        ref Jbig2ArithmeticReader decoder,
        in Jbig2BitmapSpan bitmap,
        in Span<byte> contexts,
        int y,
        int width,
        Jbig2RowTemplate template,
        in Jbig2BitmapSpan reference,
        int refDx,
        int refDy,
        bool usePrediction,
        in ReadOnlySpan<byte> skipRow)
    {
        Jbig2RowGroupInfo[] groups = template.Groups;
        Span<KnownRun> knownRuns = stackalloc KnownRun[groups.Length];
        Span<DecodedRun> decodedRuns = stackalloc DecodedRun[groups.Length];
        int knownRunCount = 0;
        int decodedRunCount = 0;

        // Mask of the run every template has next to the current pixel, at the lowest bits of the context
        uint adjacentMask = 0;

        for (int i = 0; i < groups.Length; i++)
        {
            ref readonly Jbig2RowGroupInfo group = ref groups[i];
            uint mask = (1u << (group.MaxDx - group.MinDx + 1)) - 1;

            if (group.IsReference != 0)
            {
                knownRuns[knownRunCount] = new KnownRun(group, y - refDy, refDx, mask);
                knownRunCount++;
            }
            else if (group.Dy != 0 || group.MaxDx <= -8)
            {
                knownRuns[knownRunCount] = new KnownRun(group, y, refDx: 0, mask);
                knownRunCount++;
            }
            else if (group.MaxDx == -1 && group.ContextShift == 0)
            {
                adjacentMask = mask;
            }
            else
            {
                decodedRuns[decodedRunCount] = new DecodedRun(group, mask);
                decodedRunCount++;
            }
        }

        ref byte rowRef = ref MemoryMarshal.GetReference(bitmap.GetRow(y));
        ref byte contextRef = ref MemoryMarshal.GetReference(contexts);
        ref KnownRun knownRunsRef = ref MemoryMarshal.GetReference(knownRuns);
        ref DecodedRun decodedRunsRef = ref MemoryMarshal.GetReference(decodedRuns);

        // Decoded pixels of the row, the most recent at bit 0
        uint decodedPixels = 0;
        Jbig2ArithmeticRegisters registers = decoder.Registers;

        for (int x = 0; x < width; x += 8)
        {
            // Known context bits, one 16-bit lane per pixel: pixels 0–3, then 4–7
            ulong knownContexts = 0;
            ulong nextKnownContexts = 0;

            for (int i = 0; i < knownRunCount; i++)
            {
                ref KnownRun run = ref Unsafe.Add(ref knownRunsRef, i);
                ref readonly Jbig2BitmapSpan source = ref ((run.IsReference) ? ref reference : ref bitmap);
                uint pixels = LoadPixels(source, run.Row, x + run.Column);

                ulong firstPixels = pixels >> run.WindowShift;
                ulong nextPixels = (pixels << 4) >> run.WindowShift;

                knownContexts |= (((firstPixels * ShiftedLanes) >> 3) & run.LaneMask) << run.ContextShift;
                nextKnownContexts |= (((nextPixels * ShiftedLanes) >> 3) & run.LaneMask) << run.ContextShift;
            }

            // Pixels that take a value without decoding, pixel x at bit 31
            uint presetPixels = 0;
            uint presetValues = 0;

            if (usePrediction)
            {
                presetPixels = GetUniformPixels(reference, y - refDy, x - refDx);
                presetValues = LoadPixels(reference, y - refDy, x - refDx);
            }
            else if (!skipRow.IsEmpty)
            {
                presetPixels = (uint)skipRow[x >> 3] << 24;
            }

            int bitCount = Math.Min(8, width - x);

            for (int bitIndex = 0; bitIndex < bitCount; bitIndex++)
            {
                if (bitIndex == 4)
                {
                    knownContexts = nextKnownContexts;
                }

                int bit;

                if ((int)presetPixels < 0)
                {
                    bit = (int)(presetValues >> 31);
                }
                else
                {
                    uint context = (ushort)knownContexts | (decodedPixels & adjacentMask);

                    for (int i = 0; i < decodedRunCount; i++)
                    {
                        ref DecodedRun run = ref Unsafe.Add(ref decodedRunsRef, i);
                        context |= ((decodedPixels >> run.PixelShift) & run.Mask) << run.ContextShift;
                    }

                    bit = decoder.DecodeBit(ref Unsafe.Add(ref contextRef, (int)context), ref registers);
                }

                knownContexts >>= 16;
                presetPixels <<= 1;
                presetValues <<= 1;
                decodedPixels <<= 1;

                // A predicted branch lets the next context start before this bit is known
                if (bit != 0)
                {
                    decodedPixels |= 1;
                }
            }

            Unsafe.Add(ref rowRef, x >> 3) = (byte)(decodedPixels << (8 - bitCount));
        }

        decoder.Registers = registers;
    }

    /// <summary>
    /// Returns a mask of the pixels from <paramref name="column"/> whose 3x3 neighborhood has one value,
    /// the first at bit 31. At least 8 pixels are valid.
    /// </summary>
    private static uint GetUniformPixels(in Jbig2BitmapSpan bitmap, int row, int column)
    {
        uint above = LoadPixels(bitmap, row - 1, column - 1);
        uint center = LoadPixels(bitmap, row, column - 1);
        uint below = LoadPixels(bitmap, row + 1, column - 1);
        uint ones = above & center & below;
        uint zeros = ~(above | center | below);

        return (ones & (ones << 1) & (ones << 2)) | (zeros & (zeros << 1) & (zeros << 2));
    }

    /// <summary>
    /// Returns the pixels of <paramref name="row"/> from <paramref name="column"/>, the first at bit 31.
    /// At least 25 pixels are valid; those outside the bitmap are 0.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint LoadPixels(in Jbig2BitmapSpan bitmap, int row, int column)
    {
        if ((uint)row >= (uint)bitmap.Height)
        {
            return 0;
        }

        int firstByte = column >> 3;

        if (column >= 0 && (firstByte << 3) + 32 <= bitmap.Width)
        {
            return BinaryPrimitives.ReadUInt32BigEndian(bitmap.Data.Slice((row * bitmap.Stride) + firstByte)) << (column & 7);
        }

        return LoadEdgePixels(bitmap, row, column);
    }

    private static uint LoadEdgePixels(in Jbig2BitmapSpan bitmap, int row, int column)
    {
        int validPixels = bitmap.Width - column;

        if (validPixels <= 0 || column <= -32)
        {
            return 0;
        }

        ReadOnlySpan<byte> rowData = bitmap.GetRowReadOnly(row);
        int firstByte = column >> 3;
        uint pixels = 0;

        for (int byteIndex = firstByte; byteIndex < firstByte + 4; byteIndex++)
        {
            pixels <<= 8;

            if ((uint)byteIndex < (uint)rowData.Length)
            {
                pixels |= rowData[byteIndex];
            }
        }

        pixels <<= column & 7;

        if (validPixels < 32)
        {
            pixels &= ~0u << (32 - validPixels);
        }

        return pixels;
    }

    /// <summary>
    /// A run of template pixels that are known before the 8 pixels they are read for are decoded.
    /// </summary>
    private readonly struct KnownRun
    {
        public KnownRun(in Jbig2RowGroupInfo group, int y, int refDx, uint mask)
        {
            Row = y + group.Dy;
            Column = group.MinDx - refDx;
            WindowShift = 28 - (group.MaxDx - group.MinDx);
            ContextShift = group.ContextShift;
            LaneMask = mask * EqualLanes;
            IsReference = group.IsReference != 0;
        }

        /// <summary>
        /// Row of the pixels in their bitmap.
        /// </summary>
        public readonly int Row;

        /// <summary>
        /// Column of the first pixel in its bitmap, relative to the decoded pixel.
        /// </summary>
        public readonly int Column;

        /// <summary>
        /// Shift that leaves the pixels the first 4 decoded pixels read at the lowest bits.
        /// </summary>
        public readonly int WindowShift;

        /// <summary>
        /// Lowest context bit of the run.
        /// </summary>
        public readonly int ContextShift;

        /// <summary>
        /// Mask of the run's pixels in each of the four lanes.
        /// </summary>
        public readonly ulong LaneMask;

        /// <summary>
        /// Whether the pixels are in the reference bitmap.
        /// </summary>
        public readonly bool IsReference;
    }

    /// <summary>
    /// A run of template pixels among the last decoded ones.
    /// </summary>
    private readonly struct DecodedRun
    {
        public DecodedRun(in Jbig2RowGroupInfo group, uint mask)
        {
            PixelShift = -group.MaxDx - 1;
            ContextShift = group.ContextShift;
            Mask = mask;
        }

        /// <summary>
        /// Shift that leaves the run at the lowest bits of the decoded pixels.
        /// </summary>
        public readonly int PixelShift;

        /// <summary>
        /// Lowest context bit of the run.
        /// </summary>
        public readonly int ContextShift;

        /// <summary>
        /// Mask of the run's pixels.
        /// </summary>
        public readonly uint Mask;
    }
}
