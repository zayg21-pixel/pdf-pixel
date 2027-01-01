using PdfPixel.Color;
using PdfPixel.Forms;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;

namespace PdfPixel.Annotations;

/// <summary>
/// Appearance characteristics of a widget annotation (MK dictionary).
/// </summary>
public sealed class PdfAppearanceCharacteristics
{
    private PdfAppearanceCharacteristics(PdfDictionary dictionary)
    {
        int rotation = dictionary.GetIntegerOrDefault(PdfTokens.WidgetRotationKey);

        if (rotation % 90 == 0)
        {
            Rotation = PdfRotationUtilities.Normalize(rotation);
        }

        BorderColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BCKey));
        BackgroundColor = PdfColor.FromArray(dictionary.GetArray(PdfTokens.BGKey));
        Captions = new PdfVisualStateValues<PdfString?>(
            normal: dictionary.GetString(PdfTokens.CAKey),
            rollover: dictionary.GetString(PdfTokens.RolloverCaptionKey),
            down: dictionary.GetString(PdfTokens.ACKey));
        Icons = new PdfVisualStateValues<PdfForm?>(
            normal: PdfXObject.GetXObject(dictionary, PdfTokens.NormalIconKey) as PdfForm,
            rollover: PdfXObject.GetXObject(dictionary, PdfTokens.RolloverIconKey) as PdfForm,
            down: PdfXObject.GetXObject(dictionary, PdfTokens.IXKey) as PdfForm);
        IconFit = PdfIconFit.FromDictionary(dictionary.GetDictionary(PdfTokens.IFKey));
        CaptionPosition = (PdfCaptionPosition)dictionary.GetIntegerOrDefault(PdfTokens.TPKey);
    }

    /// <summary>
    /// Gets the degrees the widget is turned counterclockwise relative to the page (/R): 0, 90, 180 or 270.
    /// </summary>
    public int Rotation { get; }

    /// <summary>
    /// Gets the color of the border (/BC), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? BorderColor { get; }

    /// <summary>
    /// Gets the color of the background (/BG), or <see langword="null"/> when absent.
    /// </summary>
    public PdfColor? BackgroundColor { get; }

    /// <summary>
    /// Gets the captions of a push button (/CA, /RC and /AC). The normal one is the mark of a check box or radio button.
    /// </summary>
    public PdfVisualStateValues<PdfString?> Captions { get; }

    /// <summary>
    /// Gets the icons of a push button (/I, /RI and /IX).
    /// </summary>
    public PdfVisualStateValues<PdfForm?> Icons { get; }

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
}
