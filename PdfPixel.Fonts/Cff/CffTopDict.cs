using PdfPixel.Geometry;
using System;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// Represents a parsed CFF Top DICT.
/// </summary>
public class CffTopDict
{
    /// <summary>
    /// The scale of the default FontMatrix [0.001 0 0 0.001 0 0], which maps a 1000-unit em to one text space unit.
    /// </summary>
    public const float DefaultFontMatrixScale = 0.001f;

    /// <summary>
    /// Gets or sets the SID of the font's weight string (e.g. "Bold", "Regular").
    /// </summary>
    public int? Weight { get; set; }

    /// <summary>
    /// Gets or sets the charstring format (1 = Type1, 2 = Type2).
    /// </summary>
    public int? CharstringType { get; set; }

    /// <summary>
    /// Gets or sets the font matrix mapping character space to text space.
    /// </summary>
    public PdfMatrix? FontMatrix { get; set; }

    /// <summary>
    /// Gets or sets the font bounding box (minX, minY, maxX, maxY). Feeds PdfFontMetrics.
    /// </summary>
    public float[]? FontBBox { get; set; }

    /// <summary>
    /// Gets or sets the italic angle in degrees counter-clockwise from vertical. Feeds PdfFontMetrics.
    /// </summary>
    public float? ItalicAngle { get; set; }

    /// <summary>
    /// Gets or sets the height of the middle of the underline in design units. Feeds PdfFontMetrics.
    /// </summary>
    public float? UnderlinePosition { get; set; }

    /// <summary>
    /// Gets or sets the thickness of the underline in design units. Feeds PdfFontMetrics.
    /// </summary>
    public float? UnderlineThickness { get; set; }

    /// <summary>
    /// Gets or sets the paint type (0 = filled, 2 = stroked).
    /// </summary>
    public int? PaintType { get; set; }

    /// <summary>
    /// Gets or sets the stroke width, used when <see cref="PaintType"/> is 2.
    /// </summary>
    public float? StrokeWidth { get; set; }

    // Offsets to other structures within the CFF data

    /// <summary>
    /// Gets or sets the charset offset, or a predefined charset ID (0, 1, 2).
    /// </summary>
    public int? CharsetOffset { get; set; }

    /// <summary>
    /// Gets or sets the encoding offset, or a predefined encoding ID (0, 1).
    /// </summary>
    public int? EncodingOffset { get; set; }

    /// <summary>
    /// Gets or sets the CharStrings INDEX offset.
    /// </summary>
    public int? CharStringsOffset { get; set; }

    /// <summary>
    /// Gets or sets the size in bytes of the Private DICT.
    /// </summary>
    public int? PrivateDictSize { get; set; }

    /// <summary>
    /// Gets or sets the offset of the Private DICT.
    /// </summary>
    public int? PrivateDictOffset { get; set; }

    /// <summary>
    /// Gets or sets the ROS (Registry-Ordering-Supplement) operator. Present only for CID-keyed fonts;
    /// its presence is what identifies the font as CID-keyed.
    /// </summary>
    public CffRos? Ros { get; set; }

    /// <summary>
    /// Gets or sets the FDArray (Font DICT INDEX) offset. Present only for CID-keyed fonts.
    /// </summary>
    public int? FdArrayOffset { get; set; }

    /// <summary>
    /// Gets or sets the FDSelect (glyph-to-Font-DICT mapping) offset. Present only for CID-keyed fonts.
    /// </summary>
    public int? FdSelectOffset { get; set; }

    /// <summary>
    /// Combines <paramref name="topDict"/>'s FontMatrix with <paramref name="fdTopDict"/>'s (if given),
    /// applying <paramref name="fdTopDict"/>'s matrix first, then <paramref name="topDict"/>'s. A
    /// missing <paramref name="topDict"/> FontMatrix combines as identity when <paramref name="fdTopDict"/>
    /// has its own; otherwise as the ordinary CFF default.
    /// </summary>
    public static PdfMatrix CombineFontMatrix(CffTopDict topDict, CffTopDict? fdTopDict)
    {
        if (topDict == null)
        {
            throw new ArgumentNullException(nameof(topDict));
        }

        PdfMatrix? topFontMatrix = topDict.FontMatrix;
        PdfMatrix? fdFontMatrix = fdTopDict?.FontMatrix;

        if (!topFontMatrix.HasValue && !fdFontMatrix.HasValue)
        {
            return PdfMatrix.CreateScale(DefaultFontMatrixScale, DefaultFontMatrixScale);
        }

        PdfMatrix effectiveTopMatrix = topFontMatrix ?? PdfMatrix.Identity;
        return effectiveTopMatrix.PreConcat(fdFontMatrix ?? PdfMatrix.Identity);
    }
}
