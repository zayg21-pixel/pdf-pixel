namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of an LZWDecode filter: the predictor shared with FlateDecode and the code length change.
/// </summary>
public sealed class PdfLzwDecodeParameters : PdfFlateDecodeParameters
{
    /// <summary>
    /// Initializes the parameters; each left <see langword="null"/> is absent.
    /// </summary>
    /// <param name="predictor">The predictor: 1 = none, 2 = TIFF predictor, 10–15 = PNG predictors.</param>
    /// <param name="colors">The number of interleaved color components per sample.</param>
    /// <param name="bitsPerComponent">The bits per color component.</param>
    /// <param name="columns">The number of samples in each row.</param>
    /// <param name="earlyChange">Whether the code length increases one code early: 1 = early, 0 = postponed.</param>
    public PdfLzwDecodeParameters(int? predictor, int? colors, int? bitsPerComponent, int? columns, int? earlyChange)
        : base(predictor, colors, bitsPerComponent, columns)
    {
        EarlyChange = earlyChange;
    }

    /// <summary>
    /// Whether the code length increases one code early (/EarlyChange): 1 = early, 0 = postponed. Null when absent.
    /// </summary>
    public int? EarlyChange { get; }
}
