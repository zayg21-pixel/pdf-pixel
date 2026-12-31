using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// A check box, or several that share one value.
/// </summary>
public sealed class PdfCheckBoxFormField : PdfToggleButtonFormField
{
    internal PdfCheckBoxFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
    }

    /// <inheritdoc />
    private protected override PdfToggleButtonMark DefaultMark => PdfToggleButtonMark.CheckMark;

    /// <inheritdoc />
    private protected override PdfString UnnamedState => Value ?? OffState;

    /// <inheritdoc />
    private protected override bool IsRoundBox(PdfToggleButtonMark mark) => false;
}
