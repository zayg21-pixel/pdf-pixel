namespace PdfPixel.Jpx;

/// <summary>
/// Multiple component transforms of a COD marker segment; a value read from a file may be none of these.
/// </summary>
public enum JpxMultiComponentTransform : byte
{
    /// <summary>
    /// No transform.
    /// </summary>
    None = 0,

    /// <summary>
    /// The first three components are transformed: RCT with the 5-3 wavelet, ICT with the 9-7.
    /// </summary>
    FirstThreeComponents = 1
}
