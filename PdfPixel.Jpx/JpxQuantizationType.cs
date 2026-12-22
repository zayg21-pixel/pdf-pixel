namespace PdfPixel.Jpx;

/// <summary>
/// Quantization types of a QCD or QCC marker segment; a value read from a file may be none of these.
/// </summary>
public enum JpxQuantizationType : byte
{
    /// <summary>
    /// No quantization.
    /// </summary>
    None = 0,

    /// <summary>
    /// Scalar derived: one step size, for the LL subband, that the other subbands derive theirs from.
    /// </summary>
    ScalarDerived = 1,

    /// <summary>
    /// Scalar expounded: one step size per subband.
    /// </summary>
    ScalarExpounded = 2
}
