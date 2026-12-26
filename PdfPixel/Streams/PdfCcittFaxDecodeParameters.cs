namespace PdfPixel.Streams;

/// <summary>
/// Parsed /DecodeParms entry of a CCITTFaxDecode filter.
/// </summary>
public sealed class PdfCcittFaxDecodeParameters : PdfDecodeParameters
{
    /// <summary>
    /// Initializes the parameters; each left <see langword="null"/> is absent.
    /// </summary>
    /// <param name="compressionScheme">The compression scheme: 0 = Group 3 1-D, &gt;0 = Group 3 2-D, &lt;0 = Group 4 2-D.</param>
    /// <param name="endOfLine">Whether each row ends with an end-of-line marker.</param>
    /// <param name="encodedByteAlign">Whether each encoded row begins on a byte boundary.</param>
    /// <param name="columns">The width of the image in pixels.</param>
    /// <param name="rows">The height of the image in scan lines.</param>
    /// <param name="endOfBlock">Whether the data ends with an end-of-block pattern.</param>
    /// <param name="blackIs1">Whether 1 bits are black pixels and 0 bits white.</param>
    /// <param name="damagedRowsBeforeError">The number of damaged rows tolerated before an error is reported.</param>
    public PdfCcittFaxDecodeParameters(
        int? compressionScheme,
        bool? endOfLine,
        bool? encodedByteAlign,
        int? columns,
        int? rows,
        bool? endOfBlock,
        bool? blackIs1,
        int? damagedRowsBeforeError)
    {
        CompressionScheme = compressionScheme;
        EndOfLine = endOfLine;
        EncodedByteAlign = encodedByteAlign;
        Columns = columns;
        Rows = rows;
        EndOfBlock = endOfBlock;
        BlackIs1 = blackIs1;
        DamagedRowsBeforeError = damagedRowsBeforeError;
    }

    /// <summary>
    /// Compression scheme (/K): 0 = Group 3 1-D, &gt;0 = Group 3 2-D, &lt;0 = Group 4 2-D. Null when absent.
    /// </summary>
    public int? CompressionScheme { get; }

    /// <summary>
    /// Whether each row ends with an end-of-line marker (/EndOfLine), or null when absent.
    /// </summary>
    public bool? EndOfLine { get; }

    /// <summary>
    /// Whether each encoded row begins on a byte boundary (/EncodedByteAlign), or null when absent.
    /// </summary>
    public bool? EncodedByteAlign { get; }

    /// <summary>
    /// Width of the image in pixels (/Columns), or null when absent.
    /// </summary>
    public int? Columns { get; }

    /// <summary>
    /// Height of the image in scan lines (/Rows), or null when absent.
    /// </summary>
    public int? Rows { get; }

    /// <summary>
    /// Whether the data ends with an end-of-block pattern (/EndOfBlock), or null when absent.
    /// </summary>
    public bool? EndOfBlock { get; }

    /// <summary>
    /// Whether 1 bits are black pixels and 0 bits white (/BlackIs1), or null when absent.
    /// </summary>
    public bool? BlackIs1 { get; }

    /// <summary>
    /// Number of damaged rows tolerated before an error is reported (/DamagedRowsBeforeError), or null when absent.
    /// </summary>
    public int? DamagedRowsBeforeError { get; }
}
