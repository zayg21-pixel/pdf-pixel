namespace PdfPixel.Jpx;

/// <summary>
/// Wavelet transforms of a COD or COC marker segment; a value read from a file may be none of these.
/// </summary>
public enum JpxWaveletTransform : byte
{
    /// <summary>
    /// 9-7 irreversible.
    /// </summary>
    Irreversible97 = 0,

    /// <summary>
    /// 5-3 reversible.
    /// </summary>
    Reversible53 = 1
}
