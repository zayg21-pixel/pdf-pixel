using PdfPixel.Objects;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Preferred treatment of a DeviceN color space (Subtype of its attributes dictionary).
/// </summary>
[PdfEnum]
public enum PdfDeviceNSubtype
{
    /// <summary>
    /// Unrecognized value.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// Every component is a subtractive tint of its colorant.
    /// </summary>
    [PdfEnumValue("DeviceN")]
    DeviceN,

    /// <summary>
    /// Process components are values of the process color space in their natural form, spot components tints of
    /// their colorants, each component evaluated on its own.
    /// </summary>
    [PdfEnumValue("NChannel")]
    NChannel
}
