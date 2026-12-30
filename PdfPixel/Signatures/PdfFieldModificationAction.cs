using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Which form fields a signature locks.
/// </summary>
[PdfEnum]
public enum PdfFieldModificationAction
{
    /// <summary>
    /// Unknown action.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// All fields.
    /// </summary>
    [PdfEnumValue("All")]
    All,

    /// <summary>
    /// Only the named fields.
    /// </summary>
    [PdfEnumValue("Include")]
    Include,

    /// <summary>
    /// All fields except the named ones.
    /// </summary>
    [PdfEnumValue("Exclude")]
    Exclude
}
