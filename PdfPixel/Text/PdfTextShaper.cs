using PdfPixel.Fonts;
using PdfPixel.Fonts.Mapping;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Text;

/// <summary>
/// Finds the glyphs of Unicode text in one typeface, and those it lacks in substitutes.
/// </summary>
internal sealed class PdfTextShaper
{
    private readonly IPdfTypeface? _typeface;
    private readonly PdfSubstitutionInfo _substitutionInfo;
    private readonly FontProvider _fontProvider;
    private readonly Dictionary<int, PdfCharacterInfo> _characters = [];

    public PdfTextShaper(IPdfTypeface? typeface, in PdfSubstitutionInfo substitutionInfo, FontProvider fontProvider)
    {
        _typeface = typeface;
        _substitutionInfo = substitutionInfo;
        _fontProvider = fontProvider ?? throw new ArgumentNullException(nameof(fontProvider));

        IPdfTypeface metricsTypeface = typeface
            ?? fontProvider.ResolveByFamilyName(substitutionInfo)
            ?? fontProvider.GetFallbackTypeface(substitutionInfo);
        Metrics = metricsTypeface.Metrics;
    }

    public PdfFontMetrics Metrics { get; }

    /// <summary>
    /// Returns one entry per code point of <paramref name="text"/>, with widths in em-relative units.
    /// </summary>
    public PdfCharacterInfo[] Shape(string text)
    {
        // TODO: [MEDIUM] add support for ligatures, kerning, right-to-left text, vertical alignment and vertical writing
        PdfValueList<PdfCharacterInfo> characters = new();
        int index = 0;

        while (index < text.Length)
        {
            int codePoint = text.GetCodePoint(index, out int length);
            index += length;

            if (!_characters.TryGetValue(codePoint, out PdfCharacterInfo character))
            {
                character = CreateCharacter(codePoint);
                _characters.Add(codePoint, character);
            }

            characters.Add(character);
        }

        return characters.Span.ToArray();
    }

    private PdfCharacterInfo CreateCharacter(int codePoint)
    {
        string unicode = char.ConvertFromUtf32(codePoint);
        IPdfTypeface? typeface = _typeface;
        ushort? glyphId = typeface?.GetGid(unicode);

        if (typeface == null || glyphId == null)
        {
            typeface = _fontProvider.GetTypefaceByUnicode(_substitutionInfo, unicode);
            glyphId = typeface.GetGid(unicode);
        }

        float width = 0f;

        if (glyphId != null)
        {
            width = typeface.GetWidth(glyphId.Value) ?? 0f;
        }

        return new PdfCharacterInfo(
            new PdfCharacterCode((uint)codePoint, sizeof(uint)),
            typeface,
            unicode,
            [glyphId],
            width,
            [width],
            xScale: 1f,
            PdfPoint.Empty,
            width);
    }
}
