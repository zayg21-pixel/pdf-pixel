using PdfPixel.Objects;
using PdfPixel.Signatures;

namespace PdfPixel.Forms;

/// <summary>
/// A signature field.
/// </summary>
public sealed class PdfSignatureFormField : PdfTerminalFormField
{
    internal PdfSignatureFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
        Signature = PdfSignature.FromDictionary(attributes.Value?.Value.AsDictionary());
    }

    /// <summary>
    /// Gets the signature (/V), or <see langword="null"/> when the field is not signed.
    /// </summary>
    public PdfSignature? Signature { get; }

    /// <summary>
    /// False for a signed field: only the appearance stream has the look of a signature, the field has nothing to draw
    /// it from.
    /// </summary>
    internal override bool NeedsAppearance => Signature == null && base.NeedsAppearance;

    // TODO: [LOW] parse the field lock (/Lock) and the seed value (/SV) dictionaries
}
