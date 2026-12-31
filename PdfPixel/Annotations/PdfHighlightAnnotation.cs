using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Transparency;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF highlight annotation.
/// </summary>
public class PdfHighlightAnnotation : PdfTextMarkupAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfHighlightAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this highlight annotation.</param>
    internal PdfHighlightAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.Highlight)
    {
    }

    /// <summary>
    /// Creates the paint the mark is composited onto the page with, multiplied with the text beneath it unless
    /// <see cref="PdfAnnotation.BlendMode"/> says otherwise.
    /// </summary>
    protected override PdfPaint? CreateGroupPaint()
        => PdfAnnotationPaintFactory.CreateGroupPaint(Opacity, BlendMode ?? PdfBlendMode.Multiply);

    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfQuadrilateral[] quads = Quadrilaterals;
        if (quads.Length == 0)
        {
            return;
        }

        PdfPaint? paint = PdfAnnotationPaintFactory.ResolvePaint(Color);
        if (paint != null)
        {
            PdfPathBuilder path = new();
            path.AddQuadrilaterals(quads);

            processor.Process(new DrawPathCommand(path.ToPath(), paint));
        }
    }

    /// <summary>
    /// Returns a string representation of this highlight annotation.
    /// </summary>
    /// <returns>A string containing the annotation type.</returns>
    public override string ToString()
    {
        if (Contents != null)
        {
            return $"Highlight Annotation: {Contents}";
        }

        return "Highlight Annotation";
    }
}
