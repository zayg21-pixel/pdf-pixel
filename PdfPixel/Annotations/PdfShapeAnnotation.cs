using PdfPixel.Annotations.Parsing;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Base class for annotations drawn as a closed shape with an interior color and a border.
/// </summary>
public abstract class PdfShapeAnnotation : PdfMarkupAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfShapeAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this annotation.</param>
    /// <param name="subtype">The annotation subtype.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="annotationObject"/> is null.</exception>
    private protected PdfShapeAnnotation(PdfObject annotationObject, PdfAnnotationSubType subtype)
        : base(annotationObject, subtype)
    {
        if (annotationObject == null)
        {
            throw new ArgumentNullException(nameof(annotationObject));
        }

        BorderEffect = PdfAnnotationBorderParser.ParseBorderEffect(annotationObject.Dictionary.GetDictionary(PdfTokens.BorderEffectKey));
    }

    /// <summary>
    /// Gets the parsed border effect (BE entry).
    /// </summary>
    public PdfAnnotationBorderEffect BorderEffect { get; }

    /// <summary>
    /// Gets the stroked bounds of the shape grown by the reach of <see cref="BorderEffect"/>, or
    /// <see cref="PdfAnnotation.Rectangle"/> when the annotation defines no shape.
    /// </summary>
    public override PdfRectangle ContentBounds
    {
        get
        {
            PdfPath? shapePath = CreateShapePath(StrokeStyle.LineWidth);

            if (shapePath != null)
            {
                return shapePath.GetBounds().InflateForStroke(StrokeStyle).Inflate(BorderEffect.GetOutset(StrokeStyle.LineWidth));
            }
            else
            {
                return base.ContentBounds;
            }
        }
    }

    /// <summary>
    /// Gets the shape grown by half its border width plus <paramref name="tolerance"/>, or the hover area of the
    /// annotation when it defines no shape.
    /// </summary>
    /// <param name="tolerance">Distance the hover area reaches beyond what is drawn.</param>
    internal override PdfPath GetHoverPath(float tolerance)
    {
        PdfPath? shapePath = CreateShapePath(StrokeStyle.LineWidth);

        if (shapePath != null)
        {
            float borderReach = (HasBorder()) ? StrokeStyle.LineWidth / 2f : 0f;
            return shapePath.Inflate(borderReach + tolerance);
        }
        else
        {
            return base.GetHoverPath(tolerance);
        }
    }

    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfPath? shapePath = CreateShapePath(StrokeStyle.LineWidth);

        if (shapePath == null)
        {
            return;
        }

        PdfPath effectPath = BorderEffect.Apply(shapePath, StrokeStyle.LineWidth);
        PdfPaint? interiorPaint = PdfAnnotationPaintFactory.ResolvePaint(InteriorColor);

        if (interiorPaint != null)
        {
            processor.Process(new DrawPathCommand(effectPath, interiorPaint));
        }

        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(Color);

        if (HasBorder() && borderPaint != null)
        {
            PdfPaint strokePaint = PdfAnnotationPaintFactory.CreateStrokePaint(borderPaint, StrokeStyle, BorderEffect);
            processor.Process(new DrawPathCommand(effectPath, strokePaint));
            DrawBevel(processor);
        }
    }

    /// <summary>
    /// Creates the outline of the shape for a border of <paramref name="lineWidth"/>, or null when the annotation
    /// defines no shape.
    /// </summary>
    internal abstract PdfPath? CreateShapePath(float lineWidth);

    /// <summary>
    /// Draws the band of a beveled or inset border inside its line, none when <see cref="BorderEffect"/> changes the
    /// outline.
    /// </summary>
    private void DrawBevel(IPdfCommandProcessor processor)
    {
        // A line lies half its width inside the shape, so the edges of the band are the middles of wider lines.
        PdfPath? outerPath = CreateShapePath(StrokeStyle.LineWidth * 2f);
        PdfPath? innerPath = CreateShapePath(StrokeStyle.LineWidth * 4f);
        bool hasEffect = BorderEffect.GetOutset(StrokeStyle.LineWidth) > 0f;

        if (outerPath != null && innerPath != null && !hasEffect)
        {
            PdfAppearanceRenderer.DrawBevel(processor, BorderStyle, outerPath, innerPath, invert: false);
        }
    }

    private bool HasBorder() => StrokeStyle.LineWidth > 0 && Color?.Components.Length != 0;
}
