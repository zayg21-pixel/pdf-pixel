using PdfPixel.Geometry;
using System;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// A single glyph of a CFF font: what evaluating its charstring needs, with the outline and width evaluated on
/// demand.
/// </summary>
public class CffCharacter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CffCharacter"/> class.
    /// </summary>
    /// <param name="localSubrs">The Local Subr INDEX the glyph's charstring calls into.</param>
    /// <param name="privateDict">The Private DICT giving the glyph's default and nominal widths, or null when
    /// there is none.</param>
    /// <param name="dict">For a CID-keyed font, the FDArray entry this specific character's FDSelect
    /// entry names. Null for a non-CID font, which has no per-character Font DICT.</param>
    internal CffCharacter(CffLazyIndex localSubrs, CffPrivateDict? privateDict, CffFontDict? dict)
    {
        LocalSubrs = localSubrs;
        PrivateDict = privateDict;
        Dict = dict;
    }

    /// <summary>
    /// Gets or sets the glyph outline. Null until evaluated.
    /// </summary>
    public PdfPath? Path { get; set; }

    /// <summary>
    /// Gets or sets the glyph's width in font design units. Null until evaluated.
    /// </summary>
    public float? Width { get; set; }

    /// <summary>
    /// Gets the Private DICT giving the glyph's default and nominal widths, or null when there is none.
    /// </summary>
    public CffPrivateDict? PrivateDict { get; }

    /// <summary>
    /// Gets, for a CID-keyed font, the FDArray entry this specific character's FDSelect entry names.
    /// Null for a non-CID font, which has no per-character Font DICT.
    /// </summary>
    public CffFontDict? Dict { get; }

    /// <summary>
    /// Gets the Local Subr INDEX the glyph's charstring calls into.
    /// </summary>
    internal CffLazyIndex LocalSubrs { get; }

    /// <summary>
    /// Combines <paramref name="font"/>'s Top DICT FontMatrix with this character's own <see cref="Dict"/>
    /// (if any), applying <see cref="Dict"/>'s matrix first, then the font's. A missing Top DICT
    /// FontMatrix combines as identity when <see cref="Dict"/> has its own; otherwise as the ordinary
    /// CFF default.
    /// </summary>
    public PdfMatrix GetEffectiveMatrix(CffFont font)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        return CffTopDict.CombineFontMatrix(font.Dict.TopDict, Dict?.TopDict);
    }
}
