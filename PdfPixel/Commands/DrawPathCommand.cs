using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Draws a path using a paint.
/// </summary>
public sealed class DrawPathCommand : PdfCommand, IPathCommand, IPaintCommand
{
    /// <summary>
    /// Initializes the command with the given path and paint.
    /// </summary>
    public DrawPathCommand(PdfPath path, PdfPaint paint)
    {
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Paint = paint ?? throw new ArgumentNullException(nameof(paint));
        Bounds = (paint.Style == PdfPaintStyle.Stroke) ? path.GetStrokeBounds(paint.RequireStrokeStyle()) : path.GetBounds();
    }

    /// <summary>
    /// Initializes the command that fills the path with <paramref name="fillPaint"/>, then strokes it with
    /// <paramref name="strokePaint"/>, as one object (ISO 32000-2 11.7.4.4).
    /// </summary>
    /// <param name="path">The path filled and stroked.</param>
    /// <param name="fillPaint">The paint the path is filled with.</param>
    /// <param name="strokePaint">The paint the path is stroked with.</param>
    /// <exception cref="ArgumentException">A paint has the wrong style.</exception>
    public DrawPathCommand(PdfPath path, PdfPaint fillPaint, PdfPaint strokePaint)
    {
        Path = path ?? throw new ArgumentNullException(nameof(path));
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

        Bounds = path.GetStrokeBounds(strokePaint.RequireStrokeStyle());
    }

    /// <inheritdoc />
    public PdfPath Path { get; }

    /// <inheritdoc />
    public PdfPaint Paint { get; }

    /// <summary>
    /// Gets the paint the path is stroked with after <see cref="Paint"/> fills it, as one object, or
    /// <see langword="null"/> when the command only fills, strokes or clips.
    /// </summary>
    public PdfPaint? StrokePaint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawPath;

    /// <inheritdoc />
    public override string ToString()
    {
        if (StrokePaint == null)
        {
            return $"{nameof(DrawPathCommand)} {PdfCommandFormatting.FormatPaint(Paint)}";
        }
        else
        {
            return $"{nameof(DrawPathCommand)} {PdfCommandFormatting.FormatPaint(Paint)} {PdfCommandFormatting.FormatPaint(StrokePaint)}";
        }
    }
}
