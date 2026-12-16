namespace PdfPixel.Jpx;

/// <summary>
/// Identifies how a colr box specifies its color space (METH); a value read from a file may be none of these.
/// </summary>
public enum JpxColorSpecificationMethod : byte
{
    /// <summary>
    /// No method defined by the standard.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// An enumerated color space.
    /// </summary>
    Enumerated = 1,

    /// <summary>
    /// A restricted ICC profile.
    /// </summary>
    RestrictedIcc = 2,

    /// <summary>
    /// Any ICC input profile.
    /// </summary>
    AnyIcc = 3,

    /// <summary>
    /// A vendor color space.
    /// </summary>
    Vendor = 4,

    /// <summary>
    /// A color space parameterized as Rec. ITU-T H.273 specifies.
    /// </summary>
    Parameterized = 5
}
