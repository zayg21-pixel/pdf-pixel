using PdfPixel.Objects;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// A colorant name of a Separation or DeviceN color space, as it affects painting: a process colorant of a CMYK color
/// space, one of the special names All and None, or any other colorant.
/// </summary>
[PdfEnum]
public enum PdfColorant
{
    /// <summary>
    /// Any other name: a spot colorant.
    /// </summary>
    [PdfEnumDefaultValue]
    Other,

    /// <summary>
    /// The cyan process colorant.
    /// </summary>
    [PdfEnumValue("Cyan")]
    Cyan,

    /// <summary>
    /// The magenta process colorant.
    /// </summary>
    [PdfEnumValue("Magenta")]
    Magenta,

    /// <summary>
    /// The yellow process colorant.
    /// </summary>
    [PdfEnumValue("Yellow")]
    Yellow,

    /// <summary>
    /// The black process colorant.
    /// </summary>
    [PdfEnumValue("Black")]
    Black,

    /// <summary>
    /// Every colorant at once.
    /// </summary>
    [PdfEnumValue("All")]
    All,

    /// <summary>
    /// No colorant: painting in it has no effect.
    /// </summary>
    [PdfEnumValue("None")]
    None
}
