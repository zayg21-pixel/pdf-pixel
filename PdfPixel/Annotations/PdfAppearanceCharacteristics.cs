using PdfPixel.Color;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Annotations;

/// <summary>
/// Appearance characteristics of a widget annotation (MK dictionary).
/// </summary>
public sealed class PdfAppearanceCharacteristics
{
    // TODO: parse the rotation (/R), the rollover and down captions (/RC, /AC), the icons (/I, /RI, /IX, /IF) and the text position (/TP).
    private PdfAppearanceCharacteristics(PdfDictionary dictionary)
    {
        BorderColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BCKey));
        BackgroundColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BGKey));
        Caption = dictionary.GetString(PdfTokens.CAKey);
    }

    /// <summary>
    /// Gets the color of the border (/BC), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? BorderColor { get; }

    /// <summary>
    /// Gets the color of the background (/BG), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? BackgroundColor { get; }

    /// <summary>
    /// Gets the caption of a button, or the mark of a check box or radio button (/CA), or <see langword="null"/> when
    /// absent.
    /// </summary>
    public PdfString? Caption { get; }

    /// <summary>
    /// The appearance characteristics of <paramref name="dictionary"/>, or <see langword="null"/> when it is absent.
    /// </summary>
    internal static PdfAppearanceCharacteristics? FromDictionary(PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        return new PdfAppearanceCharacteristics(dictionary);
    }
}
