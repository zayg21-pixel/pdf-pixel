using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// A group of radio buttons, each of them a widget of the field.
/// </summary>
public sealed class PdfRadioButtonFormField : PdfToggleButtonFormField
{
    internal PdfRadioButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
    }
}
