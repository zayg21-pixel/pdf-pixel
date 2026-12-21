using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using System;
using System.Linq;

namespace PdfPixel.Commands;

/// <summary>
/// Draws the glyphs of one Type 3 text show, each its glyph description through its group, in text space placed by
/// <see cref="Matrix"/>.
/// </summary>
public sealed class DrawType3TextCommand : PdfCommand, IMatrixCommand, IPaintCommand
{
    /// <summary>
    /// Initializes the command drawing <paramref name="glyphs"/> placed by <paramref name="matrix"/>.
    /// </summary>
    /// <param name="matrix">The text matrix the glyphs are placed by.</param>
    /// <param name="glyphs">The glyphs, in the order they are shown.</param>
    /// <param name="paint">
    /// The paint uncolored glyphs are painted in, or <see langword="null"/> when it paints nothing.
    /// </param>
    public DrawType3TextCommand(in PdfMatrix matrix, PdfType3Glyph[] glyphs, PdfPaint? paint)
    {
        Matrix = matrix;
        Glyphs = glyphs ?? throw new ArgumentNullException(nameof(glyphs));
        Paint = paint;
        Bounds = GetBounds(matrix, glyphs);
    }

    /// <inheritdoc />
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Gets the glyphs, in the order they are shown.
    /// </summary>
    public PdfType3Glyph[] Glyphs { get; }

    /// <summary>
    /// Gets the paint uncolored glyphs are painted in, or <see langword="null"/> when it paints nothing; colored glyphs
    /// paint in the colors their descriptions set.
    /// </summary>
    public PdfPaint? Paint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawType3Text;

    /// <inheritdoc />
    public override string ToString()
    {
        string paint = string.Empty;

        if (Paint != null)
        {
            paint = " " + PdfCommandFormatting.FormatPaint(Paint);
        }

        string codes = string.Join(" ", Glyphs.Select(glyph => glyph.CharacterCode.ToString()));

        return $"{nameof(DrawType3TextCommand)} [{codes}]{paint}";
    }

    /// <summary>
    /// Returns the union of the areas the glyphs paint, mapped through <paramref name="matrix"/>:
    /// <see cref="PdfRectangle.Empty"/> when there are no glyphs, <see langword="null"/> when a glyph is not bounded.
    /// </summary>
    private static PdfRectangle? GetBounds(in PdfMatrix matrix, PdfType3Glyph[] glyphs)
    {
        PdfRectangle? bounds = null;

        foreach (PdfType3Glyph glyph in glyphs)
        {
            PdfRectangle? glyphBounds = glyph.Bounds;

            if (glyphBounds == null)
            {
                return null;
            }

            if (bounds == null)
            {
                bounds = glyphBounds;
            }
            else
            {
                bounds = PdfRectangle.Union(bounds.Value, glyphBounds.Value);
            }
        }

        if (bounds == null)
        {
            return PdfRectangle.Empty;
        }

        return matrix.MapRect(bounds.Value);
    }
}
