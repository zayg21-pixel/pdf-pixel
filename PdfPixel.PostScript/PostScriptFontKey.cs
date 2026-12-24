namespace PdfPixel.PostScript;

/// <summary>
/// Keys of font dictionaries and of their private dictionaries, spelled as in PostScript.
/// </summary>
public enum PostScriptFontKey
{
    /// <summary>
    /// The name of the font.
    /// </summary>
    FontName,

    /// <summary>
    /// The matrix from glyph space to user space.
    /// </summary>
    FontMatrix,

    /// <summary>
    /// The box that encloses all glyphs, in glyph space.
    /// </summary>
    FontBBox,

    /// <summary>
    /// The glyph names by character codes.
    /// </summary>
    Encoding,

    /// <summary>
    /// The glyph descriptions by glyph names.
    /// </summary>
    CharStrings,

    /// <summary>
    /// The private dictionary of the font.
    /// </summary>
    Private,

    /// <summary>
    /// The subroutines of the glyph descriptions, in the private dictionary.
    /// </summary>
    Subrs
}
