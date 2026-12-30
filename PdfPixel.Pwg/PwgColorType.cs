namespace PdfPixel.Pwg;

/// <summary>
/// Samples each pixel of a PWG Raster page carries.
/// </summary>
public enum PwgColorType
{
    /// <summary>
    /// Red, green and blue of sRGB.
    /// </summary>
    Srgb,

    /// <summary>
    /// Red, green and blue of Adobe RGB.
    /// </summary>
    AdobeRgb,

    /// <summary>
    /// Red, green and blue of the device.
    /// </summary>
    DeviceRgb,

    /// <summary>
    /// Gray of sRGB.
    /// </summary>
    Gray,

    /// <summary>
    /// Amount of black ink.
    /// </summary>
    Black,

    /// <summary>
    /// Amounts of cyan, magenta, yellow and black ink.
    /// </summary>
    Cmyk
}
