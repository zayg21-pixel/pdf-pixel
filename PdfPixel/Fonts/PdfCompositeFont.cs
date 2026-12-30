using PdfPixel.Fonts.Mapping;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.Fonts;

/// <summary>
/// Type0 (Composite) fonts: Multi-byte character support
/// Acts as a wrapper that delegates to descendant CID fonts for actual rendering
/// Handles character encoding and script/language coordination.
/// </summary>
public class PdfCompositeFont : PdfFont
{
    private readonly PdfCMapWritingMode _writingMode;
    private readonly Dictionary<uint, string>? _toUnicode;

    internal PdfCompositeFont(PdfDictionary dictionary)
        : base(dictionary)
    {
        DescendantFonts = LoadDescendantFonts(dictionary);
        CodeToCidCMap = PdfCMapLoader.GetCMap(dictionary, PdfTokens.EncodingKey);
        _writingMode = CodeToCidCMap?.WritingMode ?? PdfCMapWritingMode.Horizontal;
        _toUnicode = PdfToUnicodeMapProvider.GetToUnicodeMap(PrimaryDescendant?.CidSystemInfo);
    }

    /// <summary>
    /// The font descriptor inherited from the primary descendant CID font.
    /// </summary>
    public override PdfFontDescriptor? FontDescriptor => PrimaryDescendant?.FontDescriptor;

    /// <summary>
    /// The typeface provided by the primary descendant CID font, or <see langword="null"/> when unavailable.
    /// </summary>
    protected internal override IPdfTypeface? Typeface => PrimaryDescendant?.Typeface;

    /// <summary>
    /// The writing mode (horizontal or vertical) determined from the CMap's WMode entry.
    /// </summary>
    protected internal override PdfCMapWritingMode WritingMode => _writingMode;

    /// <summary>
    /// The substitution info inherited from the primary descendant CID font, or the default value when no descendant is present.
    /// </summary>
    protected internal override PdfSubstitutionInfo SubstitutionInfo => PrimaryDescendant?.SubstitutionInfo ?? PdfSubstitutionInfo.Default;

    /// <summary>
    /// <see langword="true"/> when the primary descendant CID font has widths, <see langword="false"/> when there is no descendant.
    /// </summary>
    protected internal override bool HasWidths => PrimaryDescendant?.HasWidths == true;

    /// <summary>
    /// Descendant CID fonts that contain the actual font data.
    /// </summary>
    public IReadOnlyList<PdfCidFont> DescendantFonts { get; }

    /// <summary>
    /// Primary descendant font (first in array, handles most characters)
    /// This is where most properties are inherited from
    /// </summary>
    public PdfCidFont? PrimaryDescendant => (DescendantFonts?.Count > 0) ? DescendantFonts[0] : null;

    /// <summary>
    /// Optional code->CID CMap derived from the parent /Encoding entry when it is a CMap stream.
    /// May be null if /Encoding is a predefined name without an embedded stream (e.g., Identity-H).
    /// </summary>
    public PdfCMap? CodeToCidCMap { get; }

    /// <summary>
    /// Gets the character width, delegated to the appropriate descendant CID font by CID.
    /// </summary>
    public override float? GetWidth(in PdfCharacterCode code)
    {
        PdfCidFont? descendant = PrimaryDescendant;
        if (descendant == null)
        {
            return null;
        }

        if (!TryMapCodeToCid(code, out uint cid))
        {
            return null;
        }

        return descendant.GetWidthByCid(cid);
    }

    /// <summary>
    /// Returns the vertical displacement for the specified character code when the font is in vertical writing mode.
    /// Returns the default metric when horizontal writing mode is active or no descendant font is present.
    /// </summary>
    /// <param name="code">The character code to retrieve vertical metrics for.</param>
    /// <returns>The <see cref="PdfVerticalMetric"/> for the character code.</returns>
    public override PdfVerticalMetric GetVerticalDisplacement(in PdfCharacterCode code)
    {
        if (_writingMode == PdfCMapWritingMode.Horizontal)
        {
            return default;
        }

        PdfCidFont? descendant = PrimaryDescendant;
        if (descendant == null)
        {
            return default;
        }

        if (!TryMapCodeToCid(code, out uint cid))
        {
            return default;
        }

        return descendant.GetVerticalDisplacementByCid(cid);
    }

    /// <summary>
    /// Maps a length-aware content code to a numeric CID through <see cref="CodeToCidCMap"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryMapCodeToCid(in PdfCharacterCode code, out uint cid)
    {
        PdfCMap? map = CodeToCidCMap;
        if (map != null && map.TryGetCid(code, out int mapped))
        {
            cid = (uint)mapped;
            return true;
        }

        cid = 0;
        return false;
    }

    /// <summary>
    /// Builds a <see cref="PdfCidFont"/> for every entry of the /DescendantFonts array. Entries that do
    /// not construct as a CID font are left out.
    /// </summary>
    private static List<PdfCidFont> LoadDescendantFonts(PdfDictionary dictionary)
    {
        List<PdfCidFont> descendants = [];

        if (PdfFont.GetFont(dictionary, PdfTokens.DescendantFontsKey) is PdfCidFont singleDescendant)
        {
            descendants.Add(singleDescendant);
            return descendants;
        }

        PdfArray? descendantArray = dictionary.GetArray(PdfTokens.DescendantFontsKey);
        if (descendantArray == null)
        {
            return descendants;
        }

        for (int index = 0; index < descendantArray.Count; index++)
        {
            if (PdfFont.GetFont(descendantArray, index) is PdfCidFont cidFont)
            {
                descendants.Add(cidFont);
            }
        }

        return descendants;
    }

    /// <summary>
    /// Extracts character codes from raw bytes for composite fonts.
    /// Uses codespace ranges if ToUnicodeCMap is available and valid; otherwise uses code length.
    /// </summary>
    /// <param name="bytes">Raw bytes to extract character codes from.</param>
    /// <returns>Array of extracted PdfCharacterCode items.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public override PdfCharacterCode[] ExtractCharacterCodes(ReadOnlyMemory<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return Array.Empty<PdfCharacterCode>();
        }

        if (CodeToCidCMap?.HasCodeSpaceRanges == true)
        {
            PdfCMap cmap = CodeToCidCMap;
            List<PdfCharacterCode> characterCodes = [];
            int offset = 0;
            while (offset < bytes.Length)
            {
                int length = cmap.GetMaxMatchingLength(bytes.Slice(offset).Span);
                if (length == 0)
                {
                    length = 1;
                }

                characterCodes.Add(new PdfCharacterCode(bytes.Span.Slice(offset, length)));
                offset += length;
            }

            return characterCodes.ToArray();
        }

        // fallback: fixed 2-byte codes
        const int codeLength = 2;
        int count = bytes.Length / codeLength;
        var result = new PdfCharacterCode[count];
        for (int index = 0; index < count; index++)
        {
            int offset = index * codeLength;
            result[index] = new PdfCharacterCode(bytes.Span.Slice(offset, codeLength));
        }

        return result;
    }

    /// <summary>
    /// Gets the glyph ID (GID) for the specified character code in a composite font.
    /// Follows PDF spec: character code is mapped to CID using encoding/CMap, then CID is mapped to GID by descendant font.
    /// </summary>
    /// <param name="code">The character code to map to a glyph ID.</param>
    /// <returns>The glyph ID (GID) for the character code, or <see langword="null"/> if not found.</returns>
    public override ushort? GetGid(in PdfCharacterCode code)
    {
        PdfCidFont? descendant = PrimaryDescendant;
        if (descendant == null)
        {
            return null;
        }

        if (!TryMapCodeToCid(code, out uint cid))
        {
            return null;
        }

        return descendant.GetGidByCid(cid);
    }

    /// <summary>
    /// Resolves glyphs for a composite code through the descendant font's CID mapping. A CID addresses
    /// a glyph in the embedded program alone and means nothing to an installed font, so once that
    /// program is unavailable the Unicode the code stands for is the only channel left.
    /// </summary>
    protected override PdfGlyphResolution ResolveGlyphs(in PdfCharacterCode characterCode, string? renderingUnicode)
    {
        PdfGlyphResolution resolution = ResolveFromFontProgram(characterCode, renderingUnicode);

        if (!resolution.IsEmpty)
        {
            return resolution;
        }

        PdfGlyphResolution installedResolution = ResolveByInstalledFamilyGlyphIndex(characterCode);

        return (!installedResolution.IsEmpty) ? installedResolution : SubstituteByUnicode(renderingUnicode);
    }

    /// <summary>
    /// The glyph an installed copy of the family this font names addresses by glyph index. A
    /// non-embedded CIDFontType2 with an Identity ordering states the glyph indices of the font it was
    /// produced with, and those indices select the intended glyphs only in that same font; a substitute
    /// standing in for it is reached through <see cref="PdfFont.SubstituteByUnicode"/> instead.
    /// A /CIDToGIDMap turns the CID into that glyph index; without one the CID is the glyph index.
    /// </summary>
    /// <param name="characterCode">The character code to resolve a glyph for.</param>
    /// <returns>The resolved glyph, or an empty resolution when this route does not address one.</returns>
    private PdfGlyphResolution ResolveByInstalledFamilyGlyphIndex(in PdfCharacterCode characterCode)
    {
        PdfCidFont? descendant = PrimaryDescendant;

        if (descendant == null
            || descendant.Type != PdfFontSubType.CidFontType2
            || descendant.Typeface != null
            || descendant.CidSystemInfo == null
            || descendant.CidSystemInfo.Ordering?.ToPdfString() != PdfTokens.IdentityKey)
        {
            return default;
        }

        if (!TryMapCodeToCid(characterCode, out uint cid))
        {
            return default;
        }

        uint glyphIndex = cid;
        PdfCidToGidMap? cidToGidMap = descendant.CidToGidMap;

        if (cidToGidMap != null)
        {
            ushort? mappedIndex = cidToGidMap.GetGID(cid);

            if (mappedIndex == null)
            {
                return default;
            }

            glyphIndex = mappedIndex.Value;
        }

        if (glyphIndex > ushort.MaxValue)
        {
            return default;
        }

        SfntPdfTypeface? installed = FontProvider.ResolveByFamilyName(SubstitutionInfo);

        if (installed == null || !installed.IsGidExists((ushort)glyphIndex))
        {
            return default;
        }

        return new PdfGlyphResolution(installed, [(ushort)glyphIndex], isMappedByFont: true);
    }

    /// <summary>
    /// Converts a character code to its Unicode string representation.
    /// First consults the ToUnicode CMap from the base class; if that yields no result, maps the code to a CID and
    /// looks it up in the built-in CID-to-Unicode table for the font's CIDSystemInfo; if that also fails, reads the
    /// CID values of a /ToUnicode CMap that declares no <c>bfchar</c>/<c>bfrange</c> entries as Unicode code points;
    /// if that also fails, falls back to treating the character code itself as a Unicode code point.
    /// </summary>
    /// <param name="code">The character code to convert.</param>
    /// <returns>The Unicode string for the character code, or <see langword="null"/> if no mapping is found.</returns>
    public override string? GetUnicodeString(in PdfCharacterCode code)
    {
        string? baseCode = base.GetUnicodeString(code);

        if (baseCode != null)
        {
            return baseCode;
        }

        if (TryMapCodeToCid(code, out uint cid) && _toUnicode != null && _toUnicode.TryGetValue(cid, out string? resultString))
        {
            return resultString;
        }

        if (TryGetToUnicodeCidAsCodePoint(code, out string? cidCodePoint))
        {
            return cidCodePoint;
        }

        // Fallback: treat the character code itself as a Unicode code point.
        var codePoint = (int)code.Value;
        return (PdfCMap.IsValidCodePoint(codePoint)) ? char.ConvertFromUtf32(codePoint) : null;
    }

    // A /ToUnicode CMap that declares only cidchar/cidrange entries carries its target values as CIDs
    // rather than as the byte strings bfchar/bfrange would use; those values are Unicode code points.
    private bool TryGetToUnicodeCidAsCodePoint(in PdfCharacterCode code, out string? unicode)
    {
        PdfCMap? toUnicodeCMap = ToUnicodeCMap;

        if (toUnicodeCMap == null
            || toUnicodeCMap.HasUnicodeMappings
            || !toUnicodeCMap.TryGetCid(code, out int cid)
            || !PdfCMap.IsValidCodePoint(cid))
        {
            unicode = null;
            return false;
        }

        unicode = char.ConvertFromUtf32(cid);
        return true;
    }
}
