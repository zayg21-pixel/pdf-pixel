using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Mapping;

/// <summary>
/// Provides mapping from PDF character codes to glyph IDs (GIDs) for fonts whose glyphs are named (CFF and Type1).
/// For single-byte fonts, resolves code to glyph name using encoding and differences, then maps name to GID via the
/// font's glyph-name table.
/// Name-to-GID is the only mapping available for these fonts; code-to-GID is achieved through encoding-to-name resolution.
/// </summary>
internal sealed class GlyphNameByteCodeToGidMapper : IByteCodeToGidMapper
{
    private readonly ushort?[] _codeToGid = new ushort?[256];
    private readonly float?[] _codeToWidth = new float?[256];

    /// <summary>
    /// Initializes a new instance of <see cref="GlyphNameByteCodeToGidMapper"/> for the specified glyph-name table.
    /// </summary>
    /// <param name="nameToGid">The font's glyph-name-to-GID table, or null when its glyphs have no names.</param>
    /// <param name="typeface">The typeface the glyphs belong to.</param>
    /// <param name="encodingInfo">The PDF font encoding.</param>
    public GlyphNameByteCodeToGidMapper(
        IReadOnlyDictionary<PdfFontString, ushort>? nameToGid,
        IPdfTypeface typeface,
        PdfFontEncodingInfo encodingInfo)
    {
        if (typeface == null)
        {
            throw new ArgumentNullException(nameof(typeface));
        }

        if (nameToGid == null)
        {
            return;
        }

        for (int code = 0; code < 256; code++)
        {
            PdfFontString glyphName = encodingInfo.GetNameByCode((byte)code);

            if (!glyphName.IsEmpty && nameToGid.TryGetValue(glyphName, out ushort gid))
            {
                _codeToGid[code] = gid;
                _codeToWidth[code] = typeface.GetWidth(gid);
            }
        }
    }

    /// <summary>
    /// Gets the glyph ID (GID) for the specified character code.
    /// </summary>
    /// <param name="code">The PDF character code.</param>
    /// <returns>The glyph ID (GID) for the character code, or <see langword="null"/> if not found.</returns>
    public ushort? GetGid(byte code) => _codeToGid[code];

    /// <summary>
    /// Gets the glyph width for the specified character code, from the glyph's charstring metrics.
    /// </summary>
    /// <param name="code">The PDF character code.</param>
    /// <returns>The glyph width for the character code, or <see langword="null"/> if not found.</returns>
    public float? GetWidth(byte code) => _codeToWidth[code];
}
