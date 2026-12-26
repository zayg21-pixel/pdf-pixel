namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a FlateDecode filter: the predictor applied after decompression.
/// </summary>
public class PdfFlateDecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters; each left <see langword="null"/> is absent.
    /// </summary>
    /// <param name="predictor">The predictor: 1 = none, 2 = TIFF predictor, 10–15 = PNG predictors.</param>
    /// <param name="colors">The number of interleaved color components per sample.</param>
    /// <param name="bitsPerComponent">The bits per color component.</param>
    /// <param name="columns">The number of samples in each row.</param>
    public PdfFlateDecodeParameters(int? predictor, int? colors, int? bitsPerComponent, int? columns)
    {
        Predictor = predictor;
        Colors = colors;
        BitsPerComponent = bitsPerComponent;
        Columns = columns;
    }

    /// <summary>
    /// PNG/TIFF predictor method used for post-decompression sample reconstruction (/Predictor):
    /// 2 = TIFF predictor; 10–15 = PNG predictors. Null when absent.
    /// </summary>
    public int? Predictor { get; }

    /// <summary>
    /// Number of interleaved color components used by the predictor (/Colors), or null when absent.
    /// </summary>
    public int? Colors { get; }

    /// <summary>
    /// Bits per component expected by the predictor (/BitsPerComponent), or null when absent.
    /// </summary>
    public int? BitsPerComponent { get; }

    /// <summary>
    /// Number of samples in each row used by the predictor (/Columns), or null when absent.
    /// </summary>
    public int? Columns { get; }
}
