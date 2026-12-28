using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Text;

namespace PdfPixel.Annotations.Rendering;

/// <summary>
/// Utility class for drawing text on annotations without a default appearance.
/// </summary>
internal static class PdfAnnotationTextRenderer
{
    private const float LineCaptionFontSize = 12f;
    private const float LineCaptionMargin = LineCaptionFontSize / 4f;

    private static readonly PdfPaint LineCaptionPaint = PdfAnnotationPaintFactory.CreatePaint(PdfColors.GrayBlack);

    private static readonly PdfSubstitutionInfo LineCaptionFont = new(
        PdfStandardFontName.Helvetica,
        PdfSubstitutionInfo.NormalWeight,
        PdfSubstitutionInfo.NormalWidth,
        italicAngle: 0f);

    private static readonly PdfTextLayoutOptions LineCaptionOptions = new() { Alignment = PdfTextAlignment.Centered };

    /// <summary>
    /// Draws <paramref name="text"/> from its top-left corner at <paramref name="origin"/>, in the coordinate space
    /// <paramref name="matrix"/> maps to the page.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="text">The text to draw.</param>
    /// <param name="matrix">The matrix from the text's coordinate space to the page.</param>
    /// <param name="origin">The top-left corner of the text.</param>
    /// <param name="paint">The paint the text is filled with.</param>
    public static void DrawText(
        IPdfCommandProcessor processor,
        PdfTextLayout text,
        in PdfMatrix matrix,
        in PdfPoint origin,
        PdfPaint paint)
    {
        float baseline = origin.Y - text.FirstBaseline;

        foreach (PdfTextLine line in text.Lines)
        {
            PdfMatrix lineMatrix = PdfMatrix.CreateScaleTranslation(text.FontSize, -text.FontSize, origin.X + line.Left, baseline);

            processor.Process(new DrawShapedTextCommand(PdfMatrix.Concat(matrix, lineMatrix), text.GetGlyphs(line).ToArray(), paint));
            baseline -= text.LineHeight;
        }
    }

    /// <summary>
    /// Lays out <paramref name="text"/> as the caption of the line from <paramref name="lineStart"/> to
    /// <paramref name="lineEnd"/>, in Helvetica, along the line from its midpoint. An inline caption that does not fit
    /// the line goes on top of it. The top of the line is the side its leader lines extend to, and a caption on top
    /// keeps clear of the leader line extensions.
    /// </summary>
    /// <param name="document">The document whose fonts the caption is shaped with.</param>
    /// <param name="text">The caption text.</param>
    /// <param name="lineStart">The start point of the line.</param>
    /// <param name="lineEnd">The end point of the line.</param>
    /// <param name="position">Whether the caption is centered inside the line or on top of it.</param>
    /// <param name="offset">The offset of the caption along the line, then perpendicular to it.</param>
    /// <param name="lineWidth">The width of the line.</param>
    /// <param name="leaderLength">The leader line length; negative when the leader lines extend to the right of the line.</param>
    /// <param name="leaderExtension">The length the leader lines extend past the line.</param>
    /// <returns>The caption layout, or null when <paramref name="text"/> is empty.</returns>
    public static PdfLineCaptionLayout? LayoutLineCaption(
        IPdfDocumentInternal document,
        string text,
        in PdfPoint lineStart,
        in PdfPoint lineEnd,
        PdfLineCaptionPosition position,
        in PdfPoint offset,
        float lineWidth,
        float leaderLength,
        float leaderExtension)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        PdfTextShaper shaper = document.FontProvider.GetNamedFont(LineCaptionFont).Shaper;
        PdfTextLayout caption = new(text, shaper, LineCaptionFontSize, LineCaptionOptions);
        bool isInline = position == PdfLineCaptionPosition.Inline
            && caption.Width + LineCaptionFontSize <= PdfPoint.Distance(lineStart, lineEnd);
        bool isTopBelowLine = leaderLength < 0f;
        float topClearance = (lineWidth / 2f) + leaderExtension;

        float top;
        if (isInline)
        {
            top = caption.Height / 2f;
        }
        else if (isTopBelowLine)
        {
            top = -topClearance;
        }
        else
        {
            top = topClearance + caption.Height;
        }

        PdfPoint origin = new(offset.X - (caption.Width / 2f), offset.Y + top);
        PdfRectangle area = new(
            origin.X - LineCaptionMargin,
            origin.Y - caption.Height,
            origin.X + caption.Width + LineCaptionMargin,
            origin.Y);

        return new PdfLineCaptionLayout(caption, PdfAnnotationGeometry.CreateLineMatrix(lineStart, lineEnd), origin, area);
    }

    /// <summary>
    /// Draws the caption laid out by <see cref="LayoutLineCaption"/> in black.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="layout">The caption layout.</param>
    public static void DrawLineCaption(IPdfCommandProcessor processor, in PdfLineCaptionLayout layout)
        => DrawText(processor, layout.Text, layout.LineMatrix, layout.Origin, LineCaptionPaint);
}
