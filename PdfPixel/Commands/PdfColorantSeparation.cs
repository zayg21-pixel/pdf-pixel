namespace PdfPixel.Commands;

/// <summary>
/// When the colorants of a page are separated: its spot colorants kept as components of their own, overprint applied, and
/// a page that declares no blending color space blended in DeviceCMYK.
/// </summary>
public enum PdfColorantSeparation
{
    /// <summary>
    /// Never: spot colorants are painted through their alternates and overprint is ignored.
    /// </summary>
    Never,

    /// <summary>
    /// For a page that has spot colorants or overprints.
    /// </summary>
    Automatic,

    /// <summary>
    /// For every page.
    /// </summary>
    Always
}
