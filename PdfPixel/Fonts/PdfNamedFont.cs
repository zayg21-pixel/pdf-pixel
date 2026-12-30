using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Mapping;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Text;
using System;

namespace PdfPixel.Fonts;

/// <summary>
/// A font known only by its name, drawing Unicode text. A character code is the Unicode code point it stands for.
/// </summary>
internal sealed class PdfNamedFont : PdfFont
{
    private readonly SfntPdfTypeface? _typeface;

    public PdfNamedFont(in PdfSubstitutionInfo substitutionInfo, FontProvider fontProvider, ILoggerFactory loggerFactory)
        : base(substitutionInfo, fontProvider, loggerFactory)
    {
        PdfStandardFontName? standardFontName = substitutionInfo.GetStandardName();
        if (standardFontName != null)
        {
            _typeface = Standard14TypefaceLoader.GetTypeface(
                standardFontName.Value.ToPdfFontStandardName(),
                substitutionInfo.IsBold,
                substitutionInfo.IsItalic,
                loggerFactory);
        }

        Shaper = new PdfTextShaper(_typeface, substitutionInfo, fontProvider);
    }

    public PdfTextShaper Shaper { get; }

    /// <inheritdoc />
    protected internal override IPdfTypeface? Typeface => _typeface;

    /// <inheritdoc />
    protected internal override bool HasWidths => false;

    /// <inheritdoc />
    public override float? GetWidth(in PdfCharacterCode code) => null;

    /// <inheritdoc />
    public override PdfVerticalMetric GetVerticalDisplacement(in PdfCharacterCode code) => default;

    /// <inheritdoc />
    public override string? GetUnicodeString(in PdfCharacterCode code) => char.ConvertFromUtf32((int)code.Value);

    /// <inheritdoc />
    public override PdfCharacterCode[] ExtractCharacterCodes(ReadOnlyMemory<byte> bytes)
    {
        var codes = new PdfCharacterCode[bytes.Length];
        for (int index = 0; index < codes.Length; index++)
        {
            codes[index] = new PdfCharacterCode(bytes.Span[index], 1);
        }

        return codes;
    }

    /// <inheritdoc />
    public override ushort? GetGid(in PdfCharacterCode code) => _typeface?.GetGid(char.ConvertFromUtf32((int)code.Value));

    /// <inheritdoc />
    protected override PdfGlyphResolution ResolveGlyphs(in PdfCharacterCode characterCode, string? renderingUnicode)
    {
        ushort? gid = GetGid(characterCode);
        if (_typeface != null && gid != null)
        {
            return new PdfGlyphResolution(_typeface, [gid], isMappedByFont: true);
        }

        return SubstituteByUnicode(renderingUnicode);
    }
}
