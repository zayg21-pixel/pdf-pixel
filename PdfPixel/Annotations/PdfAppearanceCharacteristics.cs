using PdfPixel.Color;
using PdfPixel.Forms;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;

namespace PdfPixel.Annotations;

/// <summary>
/// Appearance characteristics of a widget annotation (MK dictionary).
/// </summary>
public sealed class PdfAppearanceCharacteristics
{
    // TODO: parse the rotation (/R).
    private PdfAppearanceCharacteristics(PdfDictionary dictionary)
    {
        BorderColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BCKey));
        BackgroundColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BGKey));
        Caption = dictionary.GetString(PdfTokens.CAKey);
        RolloverCaption = dictionary.GetString(PdfTokens.RolloverCaptionKey);
        DownCaption = dictionary.GetString(PdfTokens.ACKey);
        Icon = PdfXObject.GetXObject(dictionary, PdfTokens.NormalIconKey) as PdfForm;
        RolloverIcon = PdfXObject.GetXObject(dictionary, PdfTokens.RolloverIconKey) as PdfForm;
        DownIcon = PdfXObject.GetXObject(dictionary, PdfTokens.IXKey) as PdfForm;
        IconFit = PdfIconFit.FromDictionary(dictionary.GetDictionary(PdfTokens.IFKey));
        CaptionPosition = (PdfCaptionPosition)dictionary.GetIntegerOrDefault(PdfTokens.TPKey);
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
    /// Gets the caption of a push button under the pointer (/RC), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? RolloverCaption { get; }

    /// <summary>
    /// Gets the caption of a pressed push button (/AC), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? DownCaption { get; }

    /// <summary>
    /// Gets the icon of a push button (/I), or <see langword="null"/> when absent.
    /// </summary>
    public PdfForm? Icon { get; }

    /// <summary>
    /// Gets the icon of a push button under the pointer (/RI), or <see langword="null"/> when absent.
    /// </summary>
    public PdfForm? RolloverIcon { get; }

    /// <summary>
    /// Gets the icon of a pressed push button (/IX), or <see langword="null"/> when absent.
    /// </summary>
    public PdfForm? DownIcon { get; }

    /// <summary>
    /// Gets how the icons of a push button are placed in it (/IF).
    /// </summary>
    public PdfIconFit IconFit { get; }

    /// <summary>
    /// Gets the position of the caption of a push button relative to its icon (/TP).
    /// </summary>
    public PdfCaptionPosition CaptionPosition { get; }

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

    /// <summary>
    /// Returns the caption of a push button in <paramref name="visualState"/>, falling back to the states it has a
    /// caption for, or <see langword="null"/> when there is none.
    /// </summary>
    public PdfString? GetStateCaption(PdfAnnotationVisualStateKind visualState)
    {
        return visualState switch
        {
            PdfAnnotationVisualStateKind.Down => DownCaption ?? RolloverCaption ?? Caption,
            PdfAnnotationVisualStateKind.Rollover => RolloverCaption ?? Caption,
            _ => Caption
        };
    }

    /// <summary>
    /// Returns the icon of a push button in <paramref name="visualState"/>, falling back to the states it has an icon
    /// for, or <see langword="null"/> when there is none.
    /// </summary>
    public PdfForm? GetStateIcon(PdfAnnotationVisualStateKind visualState)
    {
        return visualState switch
        {
            PdfAnnotationVisualStateKind.Down => DownIcon ?? RolloverIcon ?? Icon,
            PdfAnnotationVisualStateKind.Rollover => RolloverIcon ?? Icon,
            _ => Icon
        };
    }
}
