using PdfPixel.Objects;

namespace PdfPixel.Annotations;

/// <summary>
/// When the icon of a push button is scaled to the button.
/// </summary>
[PdfEnum]
public enum PdfIconScaleCondition
{
    /// <summary>
    /// Always.
    /// </summary>
    [PdfEnumValue("A")]
    [PdfEnumDefaultValue]
    Always,

    /// <summary>
    /// Only when the icon is bigger than the button.
    /// </summary>
    [PdfEnumValue("B")]
    WhenBigger,

    /// <summary>
    /// Only when the icon is smaller than the button.
    /// </summary>
    [PdfEnumValue("S")]
    WhenSmaller,

    /// <summary>
    /// Never.
    /// </summary>
    [PdfEnumValue("N")]
    Never
}
