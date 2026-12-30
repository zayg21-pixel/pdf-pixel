using PdfPixel.Annotations;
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

    /// <inheritdoc />
    private protected override PdfToggleButtonMark DefaultMark => PdfToggleButtonMark.CircleMark;

    /// <inheritdoc />
    private protected override PdfAppearanceState UnnamedState => PdfAppearanceState.Off;

    /// <inheritdoc />
    private protected override bool IsRoundBox(PdfToggleButtonMark mark) => mark == PdfToggleButtonMark.CircleMark;
}
