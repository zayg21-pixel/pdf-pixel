using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Kinds of <see cref="PdfSignatureReference"/>.
/// </summary>
[PdfEnum]
public enum PdfSignatureTransformMethod
{
    /// <summary>
    /// Unknown kind.
    /// </summary>
    [PdfEnumDefaultValue]
    Unknown,

    /// <summary>
    /// Limits the changes to the document, see <see cref="PdfDocumentModificationReference"/>.
    /// </summary>
    [PdfEnumValue("DocMDP")]
    DocumentModification,

    /// <summary>
    /// Limits the changes to form fields, see <see cref="PdfFieldModificationReference"/>.
    /// </summary>
    [PdfEnumValue("FieldMDP")]
    FieldModification,

    /// <summary>
    /// Grants usage rights.
    /// </summary>
    [PdfEnumValue("UR")]
    UsageRights
}
