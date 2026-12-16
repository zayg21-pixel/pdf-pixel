namespace PdfPixel.Jpx;

/// <summary>
/// Controls sYCC→RGB conversion of the first three components during JPEG 2000 decoding, applied when they are the
/// first three selected.
/// </summary>
public enum JpxYccMode
{
    /// <summary>
    /// Apply sYCC→RGB conversion when the colr specification of highest precedence is sYCC; without colr
    /// specifications, when three components are sampled 4:2:2 or 4:2:0.
    /// </summary>
    Default,

    /// <summary>
    /// Never apply sYCC→RGB conversion.
    /// </summary>
    NoYcc,

    /// <summary>
    /// Always apply sYCC→RGB conversion.
    /// </summary>
    ForceYcc
}
