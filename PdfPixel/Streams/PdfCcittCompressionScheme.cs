namespace PdfPixel.Streams;

/// <summary>
/// The encoding of CCITT fax data (/K).
/// </summary>
public enum PdfCcittCompressionScheme
{
    /// <summary>
    /// Group 3, every row encoded on its own (/K is zero).
    /// </summary>
    Group3OneDimensional,

    /// <summary>
    /// Group 3, rows encoded on their own mixed with rows encoded against the one above (/K is positive).
    /// </summary>
    Group3TwoDimensional,

    /// <summary>
    /// Group 4, every row encoded against the one above (/K is negative).
    /// </summary>
    Group4
}
