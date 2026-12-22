namespace PdfPixel.Jpx;

/// <summary>
/// How closely a colr box represents its color space (APPROX); a value read from a file may be none of these.
/// </summary>
public enum JpxColorApproximation : byte
{
    /// <summary>
    /// Not specified.
    /// </summary>
    Unspecified = 0,

    /// <summary>
    /// Accurate.
    /// </summary>
    Accurate = 1,

    /// <summary>
    /// Approximated with exceptional quality.
    /// </summary>
    ExceptionalQuality = 2,

    /// <summary>
    /// Approximated with reasonable quality.
    /// </summary>
    ReasonableQuality = 3,

    /// <summary>
    /// Approximated with poor quality.
    /// </summary>
    PoorQuality = 4
}
