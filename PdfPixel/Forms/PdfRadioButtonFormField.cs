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
    private protected override PdfString UnnamedState => OffState;

    /// <inheritdoc />
    private protected override bool IsRoundBox(PdfToggleButtonMark mark) => mark == PdfToggleButtonMark.CircleMark;

    /// <inheritdoc />
    public override void Toggle(PdfWidgetAnnotation widget)
    {
        bool staysOn = (Flags & PdfFormFieldFlags.NoToggleToOff) != 0 && IsOn(widget);

        if (!staysOn)
        {
            base.Toggle(widget);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="widget"/> is on in the edited field. Buttons with the same state turn on together
    /// only when the field asks for it.
    /// </summary>
    private protected override bool IsTurnedOn(PdfWidgetAnnotation widget)
    {
        bool isInUnison = (Flags & PdfFormFieldFlags.RichTextOrRadiosInUnison) != 0;

        return base.IsTurnedOn(widget) && (isInUnison || widget == TurnedOnWidget);
    }
}
