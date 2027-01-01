using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Actions;

/// <summary>
/// Actions performed when the value of a form field is edited, formatted or calculated (field /AA).
/// </summary>
public sealed class PdfFormFieldAdditionalActions
{
    private PdfFormFieldAdditionalActions(PdfDictionary additionalActions)
    {
        Keystroke = PdfAction.GetAction(additionalActions, PdfTokens.KeystrokeKey);
        Format = PdfAction.GetAction(additionalActions, PdfTokens.FormatKey);
        Validate = PdfAction.GetAction(additionalActions, PdfTokens.ValidateKey);
        Calculate = PdfAction.GetAction(additionalActions, PdfTokens.CalculateKey);
    }

    /// <summary>
    /// Action performed when the user changes a character or the selection (/K), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? Keystroke { get; }

    /// <summary>
    /// Action performed before the value is formatted for display (/F), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? Format { get; }

    /// <summary>
    /// Action performed when the value is changed (/V), or <see langword="null"/> when absent.
    /// </summary>
    public PdfAction? Validate { get; }

    /// <summary>
    /// Action performed to calculate the value when the one of another field changes (/C), or <see langword="null"/>
    /// when absent.
    /// </summary>
    public PdfAction? Calculate { get; }

    /// <summary>
    /// Reads the field /AA entry, or <see langword="null"/> when it is absent.
    /// </summary>
    internal static PdfFormFieldAdditionalActions? FromField(PdfDictionary fieldDictionary)
    {
        PdfDictionary? additionalActions = fieldDictionary.GetDictionary(PdfTokens.AdditionalActionsKey);
        if (additionalActions == null)
        {
            return null;
        }

        return new PdfFormFieldAdditionalActions(additionalActions);
    }
}
