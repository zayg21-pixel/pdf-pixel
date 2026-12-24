using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Decodes JBIG2 symbol dictionary segments (ITU-T T.88 Section 6.5).
/// A symbol dictionary produces a collection of symbol bitmaps that can be
/// referenced by subsequent text region segments.
/// </summary>
internal static class Jbig2SymbolDictionaryDecoder
{
    /// <summary>
    /// Decodes a symbol dictionary segment.
    /// </summary>
    /// <param name="segmentData">Encoded segment data (after the segment header).</param>
    /// <param name="referredSymbols">Symbols from referred-to segments (imported symbols).</param>
    /// <param name="customTables">User-defined Huffman tables from referred Table segments.</param>
    /// <param name="referredContexts">Contexts retained by the last referred-to symbol dictionary.</param>
    /// <returns>The exported symbols and the contexts the segment retains.</returns>
    public static Jbig2SymbolDictionary Decode(
        in ReadOnlySpan<byte> segmentData,
        List<Jbig2Bitmap> referredSymbols,
        List<Jbig2HuffmanTable> customTables,
        Jbig2SymbolBitmapContexts? referredContexts)
    {
        if (segmentData.Length < 10)
        {
            return new Jbig2SymbolDictionary(Array.Empty<Jbig2Bitmap>(), retainedContexts: null);
        }

        Jbig2SymbolDictionarySegmentInfo info = Jbig2SegmentParser.ParseSymbolDictionaryInfo(segmentData);

        Jbig2SymbolBitmapContexts contexts = CreateBitmapContexts(info, referredContexts);

        Jbig2Bitmap[] symbols = (info.Flags.UseHuffman)
            ? DecodeHuffmanSymbols(segmentData, info, referredSymbols, customTables, contexts)
            : DecodeArithmeticSymbols(segmentData, info, referredSymbols, contexts);

        return new Jbig2SymbolDictionary(symbols, (info.Flags.ContextRetained) ? contexts : null);
    }

    private static Jbig2SymbolBitmapContexts CreateBitmapContexts(
        in Jbig2SymbolDictionarySegmentInfo info,
        Jbig2SymbolBitmapContexts? referredContexts)
    {
        if (!info.Flags.ContextUsed)
        {
            return new Jbig2SymbolBitmapContexts(info);
        }

        if (referredContexts == null || !referredContexts.HasSizesFor(info.Flags))
        {
            throw new InvalidOperationException(
                "JBIG2 symbol dictionary: the last referred-to symbol dictionary retains no matching contexts.");
        }

        return referredContexts.Clone();
    }

    private static Jbig2Bitmap[] DecodeArithmeticSymbols(
        in ReadOnlySpan<byte> segmentData,
        in Jbig2SymbolDictionarySegmentInfo info,
        List<Jbig2Bitmap> referredSymbols,
        Jbig2SymbolBitmapContexts bitmapContexts)
    {
        int newSymbolCount = info.NewSymbolCount;

        if (info.DataOffset >= segmentData.Length)
        {
            throw new InvalidOperationException(
                $"JBIG2 symbol dictionary: data offset {info.DataOffset} exceeds segment length {segmentData.Length}.");
        }

        int symbolCodeLength = Jbig2SymbolCodeLength.Compute(referredSymbols.Count + newSymbolCount);
        Jbig2SymbolArithmeticContext context = new(info, symbolCodeLength, bitmapContexts);

        return Jbig2SymbolDictionaryArithmeticDecoder.Decode(
            segmentData.Slice(info.DataOffset),
            context,
            referredSymbols);
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static Jbig2Bitmap[] DecodeHuffmanSymbols(
        in ReadOnlySpan<byte> segmentData,
        in Jbig2SymbolDictionarySegmentInfo info,
        List<Jbig2Bitmap> referredSymbols,
        List<Jbig2HuffmanTable> customTables,
        Jbig2SymbolBitmapContexts bitmapContexts)
    {
        int newSymbolCount = info.NewSymbolCount;

        // 7.4.2.1.6 Symbol dictionary segment Huffman table selection
        int customIndex = 0;

        Jbig2HuffmanTable heightTable = Jbig2StandardHuffmanTables.SelectDeltaHeight(
            info.Flags.HuffDhSelection, customTables, ref customIndex);
        Jbig2HuffmanTable widthTable = Jbig2StandardHuffmanTables.SelectDeltaWidth(
            info.Flags.HuffDwSelection, customTables, ref customIndex);
        Jbig2HuffmanTable bmSizeTable = Jbig2StandardHuffmanTables.SelectBitmapSize(
            info.Flags.HuffBmSizeSelection, customTables, ref customIndex);
        Jbig2HuffmanTable aggInstTable = Jbig2StandardHuffmanTables.SelectAggregateInstances(
            info.Flags.HuffAggInstSelection, customTables, ref customIndex);

        if (info.DataOffset >= segmentData.Length)
        {
            throw new InvalidOperationException(
                $"JBIG2 symbol dictionary: data offset {info.DataOffset} exceeds segment length {segmentData.Length}.");
        }

        ReadOnlySpan<byte> codedData = segmentData.Slice(info.DataOffset);
        Jbig2HuffmanDecoder huffDecoder = new(codedData);

        List<Jbig2Bitmap> newSymbols = new(newSymbolCount);
        int currentHeight = 0;
        List<int> symbolWidths = [];

        // SDREFAGG: per-symbol refinement coding (ITU-T T.88 Section 6.5.8.2)
        bool useRefAgg = info.Flags.UseRefinementAggregation;
        int symbolCodeLength = Math.Max(1, Jbig2SymbolCodeLength.Compute(referredSymbols.Count + newSymbolCount));
        Jbig2HuffmanTable symbolIdTable = Jbig2HuffmanTable.BuildFixedLength(symbolCodeLength);
        Jbig2ArithmeticContext refinementContext = new(
            0,
            info.Flags.RefinementTemplate,
            info.RefinementAtPixels?.AtX,
            info.RefinementAtPixels?.AtY,
            bitmapContexts.Refinement);

        // 6.5.5 Decode height classes using Huffman
        while (newSymbols.Count < newSymbolCount)
        {
            // 6.5.6 Decode delta height
            int deltaHeight = huffDecoder.DecodeValue(heightTable);
            if (deltaHeight == int.MinValue)
            {
                break;
            }

            currentHeight += deltaHeight;
            int currentWidth = 0;
            int totalWidth = 0;
            int firstSymbol = symbolWidths.Count;

            // 6.5.7 Decode symbols in this height class (terminates on OOB per spec 6.5.7)
            while (!huffDecoder.IsExhausted)
            {
                int deltaWidth = huffDecoder.DecodeValue(widthTable);
                if (deltaWidth == int.MinValue)
                {
                    // OOB signals end of height class
                    break;
                }

                currentWidth += deltaWidth;
                totalWidth += currentWidth;

                if (useRefAgg)
                {
                    // 6.5.8.2 Each symbol decoded individually via refinement aggregation
                    Jbig2Bitmap symbolBitmap = DecodeRefinementAggregate(
                        huffDecoder,
                        aggInstTable,
                        symbolIdTable,
                        currentWidth,
                        currentHeight,
                        referredSymbols,
                        newSymbols,
                        refinementContext);
                    newSymbols.Add(symbolBitmap);
                }
                else
                {
                    symbolWidths.Add(currentWidth);
                }
            }

            if (useRefAgg)
            {
                // No collective bitmap when SDREFAGG is active
                continue;
            }

            int heightClassCount = symbolWidths.Count - firstSymbol;
            if (heightClassCount == 0)
            {
                continue;
            }

            // 6.5.9 Height class collective bitmap
            int bitmapSize = huffDecoder.DecodeValue(bmSizeTable);
            huffDecoder.ByteAlign();

            // Split collective bitmap into individual symbols
            if (heightClassCount == 1)
            {
                newSymbols.Add(DecodeCollectiveBitmap(huffDecoder, codedData, bitmapSize, totalWidth, currentHeight));
            }
            else
            {
                using Jbig2Bitmap collectiveBitmap = DecodeCollectiveBitmap(huffDecoder, codedData, bitmapSize, totalWidth, currentHeight);
                int xOffset = 0;
                for (int sw = firstSymbol; sw < symbolWidths.Count; sw++)
                {
                    int w = symbolWidths[sw];
                    if (w <= 0)
                    {
                        newSymbols.Add(Jbig2Bitmap.Empty);
                        continue;
                    }

                    Jbig2Bitmap symbol = new(w, currentHeight);
                    symbol.GetSpan().Composite(collectiveBitmap.GetSpan(), -xOffset, 0, Jbig2CombinationOperator.Replace);

                    newSymbols.Add(symbol);
                    xOffset += w;
                }
            }
        }

        if (newSymbols.Count < newSymbolCount)
        {
            throw new InvalidOperationException(
                $"JBIG2 symbol dictionary: decoded {newSymbols.Count} symbols but expected {newSymbolCount}.");
        }

        // 6.5.10 Export symbols
        return ExportSymbols(huffDecoder, Jbig2StandardHuffmanTables.TableB1, referredSymbols, newSymbols);
    }

    /// <summary>
    /// Decodes the collective bitmap of a height class at the reader's position (ITU-T T.88 Section 6.5.9), MMR-coded in
    /// <paramref name="bitmapSize"/> bytes, or uncompressed when that is 0, and moves the reader past it.
    /// </summary>
    private static Jbig2Bitmap DecodeCollectiveBitmap(Jbig2HuffmanDecoder reader, in ReadOnlySpan<byte> codedData, int bitmapSize, int width, int height)
    {
        if (bitmapSize == 0)
        {
            return ReadUncompressedBitmap(reader, width, height);
        }

        int startBytePos = reader.BitPosition / 8;
        Jbig2Bitmap bitmap = Jbig2MmrDecoder.Decode(codedData.Slice(startBytePos, bitmapSize), width, height, out _, Jbig2ArrayAllocator.Instance);
        reader.SetBytePosition(startBytePos + bitmapSize);

        return bitmap;
    }

    /// <summary>
    /// Reads an uncompressed bitmap from the Huffman stream, byte-aligning after each row.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private static Jbig2Bitmap ReadUncompressedBitmap(Jbig2HuffmanDecoder reader, int width, int height)
    {
        Jbig2Bitmap bitmap = new(width, height);
        Jbig2BitmapSpan pixels = bitmap.GetSpan();

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                pixels.SetPixel(x, y, reader.ReadBit());
            }

            reader.ByteAlign();
        }

        return bitmap;
    }

    /// <summary>
    /// Decodes export flags using Huffman-coded run lengths and returns the exported symbols
    /// (ITU-T T.88 Section 6.5.10).
    /// </summary>
    private static Jbig2Bitmap[] ExportSymbols(
        Jbig2HuffmanDecoder huffDecoder,
        Jbig2HuffmanTable runLengthTable,
        List<Jbig2Bitmap> referredSymbols,
        List<Jbig2Bitmap> newSymbols)
    {
        int totalSymbols = referredSymbols.Count + newSymbols.Count;
        var exportFlags = new bool[totalSymbols];
        var currentFlag = false;
        int flagIndex = 0;

        while (flagIndex < totalSymbols)
        {
            int runLength = huffDecoder.DecodeValue(runLengthTable);
            if (runLength == int.MinValue)
            {
                break;
            }

            for (int r = 0; r < runLength && flagIndex < totalSymbols; r++)
            {
                exportFlags[flagIndex] = currentFlag;
                flagIndex++;
            }

            currentFlag = !currentFlag;
        }

        List<Jbig2Bitmap> exported = [];
        for (int i = 0; i < referredSymbols.Count; i++)
        {
            if (i < exportFlags.Length && exportFlags[i])
            {
                exported.Add(referredSymbols[i]);
            }
        }

        for (int j = 0; j < newSymbols.Count; j++)
        {
            int idx = referredSymbols.Count + j;
            if (idx < exportFlags.Length && exportFlags[idx])
            {
                exported.Add(newSymbols[j]);
            }
        }

        // Fall back to all new symbols if export produced nothing
        if (exported.Count == 0 && newSymbols.Count > 0)
        {
            return newSymbols.ToArray();
        }

        return exported.ToArray();
    }

    /// <summary>
    /// Decodes a single symbol via refinement aggregation within a Huffman-coded symbol dictionary
    /// (ITU-T T.88 Section 6.5.8.2). Reads REFAGGNINST from the aggregate instances table, then:
    /// - If 1: single-symbol refinement (6.5.8.2.2) using ID + RDX + RDY + BMSIZE + arithmetic refine.
    /// - If >1: inline text region decode (6.5.8.2) using Huffman placement.
    /// </summary>
    private static Jbig2Bitmap DecodeRefinementAggregate(
        Jbig2HuffmanDecoder huffDecoder,
        Jbig2HuffmanTable aggInstTable,
        Jbig2HuffmanTable symbolIdTable,
        int symbolWidth,
        int symbolHeight,
        List<Jbig2Bitmap> referredSymbols,
        List<Jbig2Bitmap> newSymbols,
        Jbig2ArithmeticContext refinementContext)
    {
        int refAggNinst = huffDecoder.DecodeValue(aggInstTable);

        if (refAggNinst <= 0)
        {
            return Jbig2Bitmap.Empty;
        }

        if (refAggNinst > 1)
        {
            List<Jbig2Bitmap> combinedSymbols = new(referredSymbols.Count + newSymbols.Count);
            combinedSymbols.AddRange(referredSymbols);
            combinedSymbols.AddRange(newSymbols);

            Jbig2TextRegionPlacements placements = Jbig2TextRegionDecoder.DecodeHuffmanTextRegionInline(
                huffDecoder,
                symbolWidth,
                symbolHeight,
                refAggNinst,
                combinedSymbols,
                symbolIdTable,
                refinementContext);

            return placements.CreateRegion(Jbig2ArrayAllocator.Instance);
        }

        // 6.5.8.2.2 Single instance refinement
        // (2) Read symbol ID
        int symbolId = huffDecoder.DecodeValue(symbolIdTable);

        // (3-4) Read refinement offsets using fixed tables (B.15 for RDX/RDY per ITU-T T.88 Section B.15)
        int rdx = huffDecoder.DecodeValue(Jbig2StandardHuffmanTables.TableB15);
        int rdy = huffDecoder.DecodeValue(Jbig2StandardHuffmanTables.TableB15);

        // (5) Read bitmap size and byte-align
        int bmSize = huffDecoder.DecodeValue(Jbig2StandardHuffmanTables.TableB1);
        huffDecoder.ByteAlign();

        // Resolve reference bitmap
        int totalAvailable = referredSymbols.Count + newSymbols.Count;
        Jbig2Bitmap referenceBitmap;
        if (symbolId < referredSymbols.Count)
        {
            referenceBitmap = referredSymbols[symbolId];
        }
        else if (symbolId < totalAvailable)
        {
            referenceBitmap = newSymbols[symbolId - referredSymbols.Count];
        }
        else
        {
            return new Jbig2Bitmap(symbolWidth, symbolHeight);
        }

        // (6) Arithmetic-decode refinement from embedded data
        int startByteSingle = huffDecoder.BitPosition / 8;

        // Compute actual bmSize if 0 (uncompressed size = height * stride)
        int actualBmSize = bmSize;
        if (actualBmSize == 0)
        {
            actualBmSize = symbolHeight * ((symbolWidth + 7) / 8);
        }

        ReadOnlySpan<byte> refData = huffDecoder.GetDataSpan().Slice(startByteSingle, actualBmSize);

        Jbig2ArithmeticReader refReader = new(refData);
        Jbig2Bitmap refinedBitmap = Jbig2RefinementRegionDecoder.DecodeInline(
            ref refReader,
            refinementContext,
            symbolWidth,
            symbolHeight,
            referenceBitmap,
            rdx,
            rdy);

        // (7) Advance past embedded bitmap data
        huffDecoder.SetBytePosition(startByteSingle + actualBmSize);

        return refinedBitmap;
    }
}
