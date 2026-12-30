using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Signatures;

/// <summary>
/// Limits the changes to a document after it is signed (DocMDP).
/// </summary>
public sealed class PdfDocumentModificationReference : PdfSignatureReference
{
    internal PdfDocumentModificationReference(PdfDictionary dictionary, PdfDictionary? parameters)
        : base(dictionary, PdfSignatureTransformMethod.DocumentModification)
    {
        Permission = (PdfDocumentModificationPermission?)parameters?.GetInteger(PdfTokens.PKey) ?? PdfDocumentModificationPermission.Forms;
    }

    /// <summary>
    /// Gets the changes that keep the signature valid (/P).
    /// </summary>
    public PdfDocumentModificationPermission Permission { get; }
}
