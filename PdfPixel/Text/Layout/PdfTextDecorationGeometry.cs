using PdfPixel.Fonts;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Text.Layout;

/// <summary>
/// Builds the lines under and through a text.
/// </summary>
internal static class PdfTextDecorationGeometry
{
    private const uint SpaceCode = 0x20;

    // Of the font size, for fonts that state none.
    private const float DefaultUnderlinePosition = -0.125f;
    private const float DefaultStrikeoutPosition = 0.25f;
    private const float DefaultThickness = 0.05f;

    /// <summary>
    /// Returns the lines of <paramref name="run"/> as an area to fill, or <see langword="null"/> when its style has none.
    /// </summary>
    /// <param name="run">The run the lines belong to.</param>
    /// <param name="glyphs">The glyphs of the run.</param>
    /// <param name="matrix">The matrix from the start of the run on its baseline, y up.</param>
    public static PdfPath? CreatePath(in PdfTextRun run, in ReadOnlySpan<ShapedGlyph> glyphs, in PdfMatrix matrix)
    {
        PdfTextDecoration decoration = run.Style.Decoration;

        if (decoration == PdfTextDecoration.None)
        {
            return null;
        }

        PdfFontMetrics metrics = run.Style.Metrics;
        PdfPathBuilder builder = new(matrix);
        bool isDouble = (decoration & PdfTextDecoration.DoubleUnderline) != 0;

        if (isDouble || (decoration & PdfTextDecoration.Underline) != 0)
        {
            float position = (metrics.UnderlinePosition ?? DefaultUnderlinePosition) * run.FontSize;
            float thickness = (metrics.UnderlineThickness ?? DefaultThickness) * run.FontSize;
            bool skipsSpaces = (decoration & PdfTextDecoration.WordsOnly) != 0;

            AddLine(builder, run, glyphs, position, thickness, skipsSpaces);

            if (isDouble)
            {
                AddLine(builder, run, glyphs, position - (2f * thickness), thickness, skipsSpaces);
            }
        }

        if ((decoration & PdfTextDecoration.LineThrough) != 0)
        {
            float position = (metrics.StrikeoutPosition ?? DefaultStrikeoutPosition) * run.FontSize;
            float thickness = (metrics.StrikeoutThickness ?? DefaultThickness) * run.FontSize;

            AddLine(builder, run, glyphs, position, thickness, skipsSpaces: false);
        }

        return (builder.IsEmpty) ? null : builder.ToPath();
    }

    /// <summary>
    /// Adds a line whose middle is at <paramref name="position"/>.
    /// </summary>
    private static void AddLine(
        PdfPathBuilder builder,
        in PdfTextRun run,
        in ReadOnlySpan<ShapedGlyph> glyphs,
        float position,
        float thickness,
        bool skipsSpaces)
    {
        float bottom = position - (thickness / 2f);
        float partStart = 0f;
        float x = 0f;

        foreach (ShapedGlyph glyph in glyphs)
        {
            float glyphEnd = x + (glyph.Advance * run.HorizontalScale);

            if (skipsSpaces && glyph.CharacterInfo.CharacterCode.Value == SpaceCode)
            {
                AddRectangle(builder, partStart, x, bottom, thickness);
                partStart = glyphEnd;
            }

            x = glyphEnd;
        }

        AddRectangle(builder, partStart, x, bottom, thickness);
    }

    private static void AddRectangle(PdfPathBuilder builder, float left, float right, float bottom, float height)
    {
        if (right <= left)
        {
            return;
        }

        builder.MoveTo(left, bottom);
        builder.LineTo(right, bottom);
        builder.LineTo(right, bottom + height);
        builder.LineTo(left, bottom + height);
        builder.Close();
    }
}
