using PdfPixel.Fonts.Mapping;
using PdfPixel.Geometry;

namespace PdfPixel.Fonts;

/// <summary>
/// Holds all resolved information for a single PDF character code.
/// </summary>
public readonly struct PdfCharacterInfo
{
    /// <summary>
    /// Creates a PdfCharacterInfo for a single Unicode, GID, width, etc..
    /// </summary>
    public PdfCharacterInfo(
        in PdfCharacterCode characterCode,
        IPdfTypeface typeface,
        string? unicode,
        ushort?[] gid,
        float originalWidth,
        float[] width,
        float xScale,
        in PdfPoint offset,
        float advancement)
    {
        CharacterCode = characterCode;
        Typeface = typeface;
        Unicode = unicode;
        Gid = gid;
        OriginalWidth = originalWidth;
        Width = width;
        XScale = xScale;
        Offset = offset;
        Advancement = advancement;
    }

    /// <summary>
    /// The original character code.
    /// </summary>
    public PdfCharacterCode CharacterCode { get; }

    /// <summary>
    /// Typeface used to shape this character.
    /// </summary>
    public IPdfTypeface Typeface { get; }

    /// <summary>
    /// The Unicode string for this character code.
    /// </summary>
    public string? Unicode { get; }

    /// <summary>
    /// The glyph ID collection for this character code. A <see langword="null"/> entry means no glyph
    /// was found for that position; it must not be rendered.
    /// </summary>
    public ushort?[] Gid { get; }

    /// <summary>
    /// Original character width defined in PDF font.
    /// </summary>
    public float OriginalWidth { get; }

    /// <summary>
    /// Shaped width collection for current code.
    /// </summary>
    public float[] Width { get; }

    /// <summary>
    /// X Scale factor of the character.
    /// </summary>
    public float XScale { get; }

    /// <summary>
    /// Rendering offset of the character.
    /// </summary>
    public PdfPoint Offset { get; }

    /// <summary>
    /// Horizontal or vertical displacement after rendering the character.
    /// </summary>
    public float Advancement { get; }
}
