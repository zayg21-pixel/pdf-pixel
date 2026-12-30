using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Ways a signer is authenticated.
/// </summary>
[PdfEnum]
public enum PdfSignatureAuthenticationType
{
    /// <summary>
    /// Unknown way.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// Personal identification number.
    /// </summary>
    [PdfEnumValue("PIN")]
    Pin,

    /// <summary>
    /// Password.
    /// </summary>
    [PdfEnumValue("Password")]
    Password,

    /// <summary>
    /// Fingerprint.
    /// </summary>
    [PdfEnumValue("Fingerprint")]
    Fingerprint
}
