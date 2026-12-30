using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// A field that only groups other fields and has no value or widgets of its own.
/// </summary>
public sealed class PdfFormFieldContainer : PdfFormField
{
    internal PdfFormFieldContainer(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
    }
}
