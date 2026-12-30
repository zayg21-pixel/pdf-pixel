using PdfPixel.Objects;

namespace PdfPixel.Annotations;

/// <summary>
/// How the icon of a push button is scaled to the button.
/// </summary>
[PdfEnum]
public enum PdfIconScaleType
{
    /// <summary>
    /// To fit the button, keeping the aspect ratio.
    /// </summary>
    [PdfEnumValue("P")]
    [PdfEnumDefaultValue]
    Proportional,

    /// <summary>
    /// To fill the button.
    /// </summary>
    [PdfEnumValue("A")]
    Anamorphic
}
