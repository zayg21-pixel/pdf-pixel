using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// A push button, which has no value.
/// </summary>
public sealed class PdfPushButtonFormField : PdfTerminalFormField
{
    internal PdfPushButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
    }
}
