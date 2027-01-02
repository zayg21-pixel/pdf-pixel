using PdfPixel.Fonts;

namespace PdfPixel.Text.Layout;

/// <summary>
/// A shaped character with its style.
/// </summary>
internal readonly struct PdfTextLayoutCharacter
{
    public PdfTextLayoutCharacter(in PdfCharacterInfo info, PdfTextStyle style)
    {
        Info = info;
        Style = style;
    }

    public PdfCharacterInfo Info { get; }

    public PdfTextStyle Style { get; }
}
