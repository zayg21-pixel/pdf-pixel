using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Rendering.Text;
using PdfPixel.Text;
using System;
using System.Linq;

namespace PdfPixel.Commands;

/// <summary>
/// Draws shaped text at the origin by building one or more text blobs from pre-shaped glyphs.
/// </summary>
public sealed class DrawShapedTextCommand : PdfCommand, IMatrixCommand, IPaintCommand
{
    /// <summary>
    /// Initializes the command with the given matrix, shaped glyphs and paint.
    /// </summary>
    public DrawShapedTextCommand(in PdfMatrix matrix, in ReadOnlyMemory<ShapedGlyph> shapingResult, PdfPaint paint)
    {
        Matrix = matrix;
        ShapingResult = shapingResult;
        Paint = paint ?? throw new ArgumentNullException(nameof(paint));

        PdfRectangle textBounds = PdfTextRenderUtilities.GetTextBounds(shapingResult.Span, matrix);

        if (paint.Style == PdfPaintStyle.Stroke)
        {
            Bounds = textBounds.InflateForStroke(paint.RequireStrokeStyle());
        }
        else
        {
            Bounds = textBounds;
        }
    }

    /// <summary>
    /// Initializes the command that fills the glyphs with <paramref name="fillPaint"/>, then strokes them with
    /// <paramref name="strokePaint"/>, as one object (ISO 32000-2 11.7.4.4).
    /// </summary>
    /// <param name="matrix">The text matrix the glyphs are placed by.</param>
    /// <param name="shapingResult">The pre-shaped glyphs.</param>
    /// <param name="fillPaint">The paint the glyphs are filled with.</param>
    /// <param name="strokePaint">The paint the glyphs are stroked with.</param>
    /// <exception cref="ArgumentException">A paint has the wrong style.</exception>
    public DrawShapedTextCommand(in PdfMatrix matrix, in ReadOnlyMemory<ShapedGlyph> shapingResult, PdfPaint fillPaint, PdfPaint strokePaint)
    {
        Matrix = matrix;
        ShapingResult = shapingResult;
        Paint = fillPaint ?? throw new ArgumentNullException(nameof(fillPaint));
        StrokePaint = strokePaint ?? throw new ArgumentNullException(nameof(strokePaint));

        if (fillPaint.Style != PdfPaintStyle.Fill)
        {
            throw new ArgumentException("The fill paint must have the Fill style.", nameof(fillPaint));
        }

        if (strokePaint.Style != PdfPaintStyle.Stroke)
        {
            throw new ArgumentException("The stroke paint must have the Stroke style.", nameof(strokePaint));
        }

        Bounds = PdfTextRenderUtilities.GetTextBounds(shapingResult.Span, matrix).InflateForStroke(strokePaint.RequireStrokeStyle());
    }

    /// <inheritdoc />
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Gets the pre-shaped glyphs drawn by this command.
    /// </summary>
    public ReadOnlyMemory<ShapedGlyph> ShapingResult { get; }

    /// <inheritdoc />
    public PdfPaint Paint { get; }

    /// <summary>
    /// Gets the paint the glyphs are stroked with after <see cref="Paint"/> fills them, as one object, or
    /// <see langword="null"/> when the command only fills or strokes.
    /// </summary>
    public PdfPaint? StrokePaint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawShapedText;

    /// <inheritdoc />
    public override string ToString()
    {
        string chars = string.Join(" ", ShapingResult.Span.ToArray().Select(glyph => $"{glyph.CharacterInfo.Unicode}/{glyph.GlyphId}"));
        string strokePaint = string.Empty;

        if (StrokePaint != null)
        {
            strokePaint = " " + PdfCommandFormatting.FormatPaint(StrokePaint);
        }

        return $"{nameof(DrawShapedTextCommand)} {PdfCommandFormatting.FormatMatrix(Matrix)} {PdfCommandFormatting.FormatPaint(Paint)}{strokePaint} \"{chars}\"";
    }
}
