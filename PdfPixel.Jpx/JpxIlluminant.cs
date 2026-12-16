namespace PdfPixel.Jpx;

/// <summary>
/// Identifies the illuminant of CIELab color data (IL); a value read from a file may be none of these.
/// </summary>
public enum JpxIlluminant : uint
{
    /// <summary>
    /// No illuminant defined by the standard.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// CIE illuminant D50.
    /// </summary>
    D50 = 0x00443530,

    /// <summary>
    /// CIE illuminant D65.
    /// </summary>
    D65 = 0x00443635,

    /// <summary>
    /// CIE illuminant D75.
    /// </summary>
    D75 = 0x00443735,

    /// <summary>
    /// CIE illuminant A.
    /// </summary>
    A = 0x00005341,

    /// <summary>
    /// CIE illuminant C.
    /// </summary>
    C = 0x00005343,

    /// <summary>
    /// CIE illuminant F2.
    /// </summary>
    F2 = 0x00004632,

    /// <summary>
    /// CIE illuminant F7.
    /// </summary>
    F7 = 0x00004637,

    /// <summary>
    /// CIE illuminant F11.
    /// </summary>
    F11 = 0x00463131,

    /// <summary>
    /// An illuminant given by its color temperature.
    /// </summary>
    ColorTemperature = 0x43540000
}
