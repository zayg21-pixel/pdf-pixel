using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Measures;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Base class for annotations drawn as an open line with an ending at its start and its end.
/// </summary>
public abstract class PdfOpenLineAnnotation : PdfMarkupAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfOpenLineAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this annotation.</param>
    /// <param name="subtype">The annotation subtype.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotationObject"/> is null.</exception>
    private protected PdfOpenLineAnnotation(PdfObject annotationObject, PdfAnnotationSubType subtype)
        : base(annotationObject, subtype)
    {
        if (annotationObject == null)
        {
            throw new ArgumentNullException(nameof(annotationObject));
        }

        PdfArray? lineEndingArray = annotationObject.Dictionary.GetArray(PdfTokens.LineEndingKey);
        if (lineEndingArray?.Count >= 2)
        {
            StartLineEnding = lineEndingArray.GetNameOrDefault(0).AsEnum<PdfLineEndingStyle>();
            EndLineEnding = lineEndingArray.GetNameOrDefault(1).AsEnum<PdfLineEndingStyle>();
        }

        Measure = PdfMeasure.GetMeasure(annotationObject.Dictionary, PdfTokens.MeasureKey);
    }

    /// <summary>
    /// Gets the starting point for bubble placement, using the start of the line.
    /// </summary>
    public override PdfPoint ContentStart => PdfAnnotationGeometry.GetStartPoint(DrawingPath) ?? base.ContentStart;

    /// <summary>
    /// Gets the stroked bounds of everything drawn along the line grown by the reach of its line endings, or
    /// <see cref="PdfAnnotation.Rectangle"/> when there is no line.
    /// </summary>
    public override PdfRectangle ContentBounds
    {
        get
        {
            PdfPath? contentPath = CreateContentPath();

            if (contentPath != null)
            {
                float endingsReach = PdfAnnotationLineEndingRenderer.GetEndingsReach(StartLineEnding, EndLineEnding, StrokeStyle.LineWidth);

                return contentPath.GetBounds().InflateForStroke(StrokeStyle).Inflate(endingsReach);
            }
            else
            {
                return base.ContentBounds;
            }
        }
    }

    /// <summary>
    /// Gets the line ending style at the start point.
    /// </summary>
    public PdfLineEndingStyle StartLineEnding { get; }

    /// <summary>
    /// Gets the line ending style at the end point.
    /// </summary>
    public PdfLineEndingStyle EndLineEnding { get; }

    /// <summary>
    /// Gets the scale and units that apply to the line (/Measure), or <see langword="null"/> when absent.
    /// </summary>
    public PdfMeasure? Measure { get; }

    /// <summary>
    /// Gets the line that is drawn, or null when the annotation defines none.
    /// </summary>
    internal abstract PdfPath? DrawingPath { get; }

    /// <summary>
    /// Gets everything drawn along the line grown by half the line width plus <paramref name="tolerance"/>, or the hover
    /// area of the annotation when there is no line.
    /// </summary>
    /// <param name="tolerance">Distance the hover area reaches beyond what is drawn.</param>
    internal override PdfPath GetHoverPath(float tolerance)
    {
        PdfPath? contentPath = CreateContentPath();

        if (contentPath != null)
        {
            return contentPath.Inflate((StrokeStyle.LineWidth / 2f) + tolerance);
        }
        else
        {
            return base.GetHoverPath(tolerance);
        }
    }

    /// <summary>
    /// Returns the path of everything drawn along the line except its endings, or null when there is no line. By default
    /// <see cref="DrawingPath"/>.
    /// </summary>
    private protected virtual PdfPath? CreateContentPath() => DrawingPath;

    /// <summary>
    /// Draws the endings of the line, stroked with the color of <paramref name="linePaint"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="linePaint">The paint of the line, or null when it has none.</param>
    private protected void DrawLineEndings(IPdfCommandProcessor processor, PdfPaint? linePaint)
    {
        PdfPathEnds? pathEnds = PdfAnnotationGeometry.GetPathEnds(DrawingPath);

        if (pathEnds == null)
        {
            return;
        }

        PdfPathEnds ends = pathEnds.Value;
        PdfPaint? interiorPaint = PdfAnnotationPaintFactory.ResolvePaint(InteriorColor);

        PdfAnnotationLineEndingRenderer.DrawLineEnding(
            processor,
            ends.Start,
            ends.AfterStart,
            StartLineEnding,
            StrokeStyle.LineWidth,
            linePaint,
            interiorPaint);

        PdfAnnotationLineEndingRenderer.DrawLineEnding(
            processor,
            ends.End,
            ends.BeforeEnd,
            EndLineEnding,
            StrokeStyle.LineWidth,
            linePaint,
            interiorPaint);
    }
}
