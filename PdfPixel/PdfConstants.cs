namespace PdfPixel;

/// <summary>
/// Constants shared across the library.
/// </summary>
internal static class PdfConstants
{
    /// <summary>
    /// Levels followed in objects that lead to one another or nest; deeper ones are treated as invalid.
    /// </summary>
    public const int MaximumDepth = 10;

    /// <summary>
    /// Bytes read from a stream at a time.
    /// </summary>
    public const int StreamChunkSize = 4096;
}
