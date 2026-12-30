using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// An option of a <see cref="PdfChoiceFormField"/>.
/// </summary>
public sealed class PdfChoiceFormFieldOption
{
    internal PdfChoiceFormFieldOption(in PdfString exportValue, in PdfString displayText)
    {
        ExportValue = exportValue;
        DisplayText = displayText;
    }

    /// <summary>
    /// Gets the value the option is exported as.
    /// </summary>
    public PdfString ExportValue { get; }

    /// <summary>
    /// Gets the text shown for the option.
    /// </summary>
    public PdfString DisplayText { get; }
}
