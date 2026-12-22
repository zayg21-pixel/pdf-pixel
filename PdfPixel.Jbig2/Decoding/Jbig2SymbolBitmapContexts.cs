using System;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Arithmetic coding contexts of the symbol bitmaps of a symbol dictionary (ITU-T T.88 Section 7.4.2.2).
/// </summary>
internal sealed class Jbig2SymbolBitmapContexts
{
    /// <summary>
    /// Creates zeroed contexts for a symbol dictionary.
    /// </summary>
    /// <param name="segmentInfo">Parsed segment header of the symbol dictionary.</param>
    public Jbig2SymbolBitmapContexts(in Jbig2SymbolDictionarySegmentInfo segmentInfo)
    {
        Generic = new byte[GetGenericSize(segmentInfo.Flags)];
        Refinement = new byte[GetRefinementSize(segmentInfo.Flags)];
    }

    private Jbig2SymbolBitmapContexts(byte[] generic, byte[] refinement)
    {
        Generic = generic;
        Refinement = refinement;
    }

    /// <summary>
    /// Generic region contexts, empty when the dictionary is Huffman coded.
    /// </summary>
    public byte[] Generic { get; }

    /// <summary>
    /// Generic refinement region contexts, empty when the dictionary has no refinement/aggregate coding.
    /// </summary>
    public byte[] Refinement { get; }

    /// <summary>
    /// Returns a copy of the contexts with their current values.
    /// </summary>
    public Jbig2SymbolBitmapContexts Clone() => new(Generic.AsSpan().ToArray(), Refinement.AsSpan().ToArray());

    /// <summary>
    /// Returns whether the contexts have the sizes a symbol dictionary with <paramref name="flags"/> uses.
    /// </summary>
    public bool HasSizesFor(in Jbig2SymbolDictionaryFlags flags)
    {
        return Generic.Length == GetGenericSize(flags)
            && Refinement.Length == GetRefinementSize(flags);
    }

    private static int GetGenericSize(in Jbig2SymbolDictionaryFlags flags)
    {
        if (flags.UseHuffman)
        {
            return 0;
        }

        return flags.Template switch
        {
            0 => 1 << 16,
            1 => 1 << 13,
            2 => 1 << 10,
            3 => 1 << 10,
            _ => 1 << 16
        };
    }

    private static int GetRefinementSize(in Jbig2SymbolDictionaryFlags flags)
    {
        if (!flags.UseRefinementAggregation)
        {
            return 0;
        }

        return (flags.RefinementTemplate == 0) ? 1 << 13 : 1 << 10;
    }
}
