using System;
using System.IO;

namespace PdfPixel.Fonts.Substitution;

/// <summary>
/// Loads a typeface by substitution parameters from the fonts registered with it and from whatever font
/// source is available, such as the installed system fonts. An implementation only loads: candidate
/// selection, caching, and the lifetime of what it returns all belong to the caller. Whoever creates a
/// substitutor disposes it, after the documents and typefaces that use it.
/// </summary>
public interface IFontSubstitutor : IDisposable
{
    /// <summary>
    /// Registers every font of a font file. Register fonts before reading the documents they are for: a
    /// document keeps the fonts it already resolved.
    /// </summary>
    /// <param name="fontStream">
    /// A seekable stream of a TrueType or OpenType font file or collection. The substitutor owns it from this
    /// call on.
    /// </param>
    /// <returns><see langword="true"/> when the file holds a font that can be read.</returns>
    bool RegisterFont(Stream fontStream);

    /// <summary>
    /// Loads the font family named by <paramref name="substitutionInfo"/>, in the closest available
    /// style. Whether the resolved font covers the character being shaped is the caller's decision
    /// to make.
    /// </summary>
    /// <param name="substitutionInfo">Names the font family and style to load.</param>
    /// <returns>A newly constructed typeface, or <see langword="null"/> when the family is not available.</returns>
    SfntPdfTypeface? ResolveByFamilyName(in PdfSubstitutionInfo substitutionInfo);

    /// <summary>
    /// Loads the available font best able to render the first codepoint in <paramref name="unicode"/>,
    /// preferring the family named by <paramref name="substitutionInfo"/>.
    /// </summary>
    /// <param name="substitutionInfo">Names the preferred font family and style to load.</param>
    /// <param name="unicode">The Unicode text whose first codepoint to load a font for.</param>
    /// <returns>A newly constructed typeface, or <see langword="null"/> when no available font can render it.</returns>
    SfntPdfTypeface? ResolveByCharacter(in PdfSubstitutionInfo substitutionInfo, string unicode);

    /// <summary>
    /// Loads the source's own last-resort typeface, used when no family and no character lookup
    /// produced a match.
    /// </summary>
    /// <returns>A newly constructed typeface, or <see langword="null"/> when the source has none.</returns>
    SfntPdfTypeface? GetFallbackTypeface();
}
