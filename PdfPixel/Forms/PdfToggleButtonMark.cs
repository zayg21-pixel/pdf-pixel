using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// Mark a check box or radio button shows when it is on, named by a character of the ZapfDingbats font.
/// </summary>
[PdfEnum]
public enum PdfToggleButtonMark
{
    /// <summary>
    /// No mark or an unknown one.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// Check mark, the default of check boxes.
    /// </summary>
    [PdfEnumValue("4")]
    CheckMark,

    /// <summary>
    /// Diagonal cross.
    /// </summary>
    [PdfEnumValue("8")]
    CrossMark,

    /// <summary>
    /// Filled circle, the default of radio buttons.
    /// </summary>
    [PdfEnumValue("l")]
    CircleMark,

    /// <summary>
    /// Filled diamond.
    /// </summary>
    [PdfEnumValue("u")]
    DiamondMark,

    /// <summary>
    /// Filled square.
    /// </summary>
    [PdfEnumValue("n")]
    SquareMark,

    /// <summary>
    /// Filled star.
    /// </summary>
    [PdfEnumValue("H")]
    StarMark
}
