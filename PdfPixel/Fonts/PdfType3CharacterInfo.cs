using PdfPixel.Geometry;
using PdfPixel.Memory;

namespace PdfPixel.Fonts;

/// <summary>
/// Holds the character procedure and description of a Type 3 character. The description is read from its CharProc
/// stream; the glyph itself is recorded in the graphics state it inherits from the text-showing operator.
/// </summary>
public sealed class PdfType3CharacterInfo
{
    /// <summary>
    /// Gets a singleton instance representing an undefined character (no character procedure/description available).
    /// </summary>
    public static PdfType3CharacterInfo Undefined { get; } = new(
        content: null,
        0,
        new PdfType3GlyphDescription(PdfSize.Empty, boundingBox: null, usesResources: false, paintsShading: false, strokes: false));

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfType3CharacterInfo"/> class.
    /// </summary>
    /// <param name="content">Decoded CharProc content stream, owned by the font; null when not defined.</param>
    /// <param name="objectNumber">Object number of the CharProc stream, guarding against recursive glyphs.</param>
    /// <param name="description">Description read from the CharProc stream.</param>
    internal PdfType3CharacterInfo(PdfMemoryBlock? content, uint objectNumber, in PdfType3GlyphDescription description)
    {
        Content = content;
        ObjectNumber = objectNumber;
        Description = description;
    }

    /// <summary>
    /// True when the character procedure was found and has content.
    /// </summary>
    public bool IsDefined => Content != null;

    /// <summary>
    /// Gets the description read from the CharProc stream.
    /// </summary>
    public PdfType3GlyphDescription Description { get; }

    /// <summary>
    /// Gets a value indicating whether the character is colored. Defined as the bounding box being absent.
    /// </summary>
    public bool IsColored => !Description.BoundingBox.HasValue;

    /// <summary>
    /// Gets the decoded CharProc content stream, owned by the font; null when not defined.
    /// </summary>
    internal PdfMemoryBlock? Content { get; }

    /// <summary>
    /// Gets the object number of the CharProc stream.
    /// </summary>
    internal uint ObjectNumber { get; }
}
