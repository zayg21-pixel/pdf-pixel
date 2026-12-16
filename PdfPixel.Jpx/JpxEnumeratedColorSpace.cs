namespace PdfPixel.Jpx;

/// <summary>
/// Identifies an enumerated color space of a colr box (EnumCS); a value read from a file may be none of these.
/// </summary>
public enum JpxEnumeratedColorSpace : uint
{
    /// <summary>
    /// Bi-level.
    /// </summary>
    Bilevel = 0,

    /// <summary>
    /// YCbCr(1).
    /// </summary>
    YCbCr1 = 1,

    /// <summary>
    /// YCbCr(2).
    /// </summary>
    YCbCr2 = 3,

    /// <summary>
    /// YCbCr(3).
    /// </summary>
    YCbCr3 = 4,

    /// <summary>
    /// PhotoYCC.
    /// </summary>
    PhotoYcc = 9,

    /// <summary>
    /// CMY.
    /// </summary>
    Cmy = 11,

    /// <summary>
    /// CMYK.
    /// </summary>
    Cmyk = 12,

    /// <summary>
    /// YCCK.
    /// </summary>
    Ycck = 13,

    /// <summary>
    /// CIELab.
    /// </summary>
    CieLab = 14,

    /// <summary>
    /// Bi-level(2).
    /// </summary>
    Bilevel2 = 15,

    /// <summary>
    /// sRGB.
    /// </summary>
    StandardRgb = 16,

    /// <summary>
    /// Greyscale.
    /// </summary>
    Grayscale = 17,

    /// <summary>
    /// sYCC.
    /// </summary>
    StandardYcc = 18,

    /// <summary>
    /// CIEJab.
    /// </summary>
    CieJab = 19,

    /// <summary>
    /// e-sRGB.
    /// </summary>
    ExtendedStandardRgb = 20,

    /// <summary>
    /// ROMM-RGB.
    /// </summary>
    RommRgb = 21,

    /// <summary>
    /// YPbPr(1125/60).
    /// </summary>
    YPbPr1125By60 = 22,

    /// <summary>
    /// YPbPr(1250/50).
    /// </summary>
    YPbPr1250By50 = 23,

    /// <summary>
    /// e-sYCC.
    /// </summary>
    ExtendedStandardYcc = 24,

    /// <summary>
    /// scRGB.
    /// </summary>
    ScRgb = 25,

    /// <summary>
    /// scRGB grayscale.
    /// </summary>
    ScRgbGrayscale = 26
}
