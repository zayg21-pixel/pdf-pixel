using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Kinds of <see cref="PdfSignature"/>.
/// </summary>
[PdfEnum]
public enum PdfSignatureType
{
    /// <summary>
    /// A signature.
    /// </summary>
    [PdfEnumDefaultValue]
    [PdfEnumValue("Sig")]
    Signature,

    /// <summary>
    /// A document timestamp.
    /// </summary>
    [PdfEnumValue("DocTimeStamp")]
    DocumentTimestamp
}
