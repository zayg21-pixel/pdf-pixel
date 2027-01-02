using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Fonts.Substitution;

/// <summary>
/// Reads font names outside font dictionaries: of resources that are missing, and of the families in rich text.
/// </summary>
internal static class PdfFontNames
{
    /// <summary>
    /// Acrobat's default resource names for the standard 14 fonts.
    /// </summary>
    private static readonly Dictionary<string, string> ShortNames = new(StringComparer.Ordinal)
    {
        ["Helv"] = "Helvetica",
        ["HeBo"] = "Helvetica-Bold",
        ["HeOb"] = "Helvetica-Oblique",
        ["HeBO"] = "Helvetica-BoldOblique",
        ["TiRo"] = "Times-Roman",
        ["TiBo"] = "Times-Bold",
        ["TiIt"] = "Times-Italic",
        ["TiBI"] = "Times-BoldItalic",
        ["Cour"] = "Courier",
        ["CoBo"] = "Courier-Bold",
        ["CoOb"] = "Courier-Oblique",
        ["CoBO"] = "Courier-BoldOblique",
        ["Symb"] = "Symbol",
        ["ZaDb"] = "ZapfDingbats"
    };

    /// <summary>
    /// Returns the font named <paramref name="name"/>, a PostScript name or a short name.
    /// </summary>
    public static PdfSubstitutionInfo ParseFontName(string name)
    {
        string fullName = (ShortNames.TryGetValue(name, out string? standardName)) ? standardName : name;

        return PdfSubstitutionInfo.Parse((PdfString)fullName, descriptor: null);
    }

    /// <summary>
    /// Returns the font of the family <paramref name="name"/>, which can also be a font name as in
    /// <see cref="ParseFontName"/>.
    /// </summary>
    public static PdfSubstitutionInfo ParseFamilyName(string name)
    {
        string compactName = string.Concat(name.Where(character => !char.IsWhiteSpace(character)));
        PdfSubstitutionInfo font = ParseFontName(compactName);

        if (font.GetStandardName() != null || name.All(IsPostScriptNameCharacter))
        {
            return font;
        }

        return new PdfSubstitutionInfo(name, PdfSubstitutionInfo.NormalWeight, PdfSubstitutionInfo.NormalWidth, italicAngle: 0f);
    }

    private static bool IsPostScriptNameCharacter(char character) => character is > ' ' and <= '~';
}
