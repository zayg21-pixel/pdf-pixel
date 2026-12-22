namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Decoded symbol dictionary segment.
/// </summary>
internal sealed class Jbig2SymbolDictionary
{
    public Jbig2SymbolDictionary(Jbig2Bitmap[] symbols, Jbig2SymbolBitmapContexts? retainedContexts)
    {
        Symbols = symbols;
        RetainedContexts = retainedContexts;
    }

    /// <summary>
    /// Exported symbols.
    /// </summary>
    public Jbig2Bitmap[] Symbols { get; }

    /// <summary>
    /// Symbol bitmap contexts after decoding, or <see langword="null"/> when the segment does not retain them.
    /// </summary>
    public Jbig2SymbolBitmapContexts? RetainedContexts { get; }
}
