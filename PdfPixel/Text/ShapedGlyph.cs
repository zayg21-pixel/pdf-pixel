using PdfPixel.Fonts;

namespace PdfPixel.Text;

/// <summary>
/// Represents a shaped glyph with its width and optional additional advance after the glyph.
/// </summary>
public readonly struct ShapedGlyph
{
    /// <summary>
    /// Initializes a new <see cref="ShapedGlyph"/> with its character info, glyph identifier, and layout metrics.
    /// </summary>
    public ShapedGlyph(
        in PdfCharacterInfo pdfCharacterInfo,
        bool isCharacterStart,
        ushort? glyphId,
        float advance,
        float scale,
        float x,
        float y)
    {
        CharacterInfo = pdfCharacterInfo;
        IsCharacterStart = isCharacterStart;
        GlyphId = glyphId;
        Advance = advance;
        Scale = scale;
        X = x;
        Y = y;
    }

    /// <summary>
    /// Original character information.
    /// </summary>
    public PdfCharacterInfo CharacterInfo { get; }

    /// <summary>
    /// Gets the glyph identifier, or <see langword="null"/> if none was found.
    /// </summary>
    public ushort? GlyphId { get; }

    /// <summary>
    /// Gets whether this is the first or only glyph of its character.
    /// </summary>
    public bool IsCharacterStart { get; }

    /// <summary>
    /// Advance after X/Y till the edge depending of writing mode.
    /// </summary>
    public float Advance { get; }

    /// <summary>
    /// Scale factor applied to the glyph.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// X position of the glyph.
    /// </summary>
    public float X { get; }

    /// <summary>
    /// Y position of the glyph.
    /// </summary>
    public float Y { get; }

    /// <summary>
    /// Returns a string representation of the shaped glyph, including GlyphId, Unicode, and coordinates.
    /// </summary>
    public override string ToString() => $"GlyphId={GlyphId}, Unicode='{CharacterInfo.Unicode}', X={X}, Y={Y}";
}
