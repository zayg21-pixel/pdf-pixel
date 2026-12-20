using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF strikeout annotation.
/// </summary>
public class PdfStrikeOutAnnotation : PdfTextMarkupAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfStrikeOutAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this strikeout annotation.</param>
    internal PdfStrikeOutAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.StrikeOut)
    {
    }

    internal override bool RenderFallback(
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
            return false;
        }

        PdfPaint? linePaint = PdfAnnotationPaintFactory.ResolvePaint(Color);

        if (linePaint != null)
        {
            PdfPaint paint = PdfAnnotationPaintFactory.CreateStrokePaint(linePaint);

            foreach (PdfQuadrilateral quad in quads)
            {
                float startX = (quad.First.X + quad.Fourth.X) / 2;
                float startY = (quad.First.Y + quad.Fourth.Y) / 2;
                float endX = (quad.Second.X + quad.Third.X) / 2;
                float endY = (quad.Second.Y + quad.Third.Y) / 2;

                PdfPathBuilder linePath = new();
                linePath.MoveTo(startX, startY);
                linePath.LineTo(endX, endY);
                processor.Process(new DrawPathCommand(linePath.ToPath(), paint));
            }
        }

        return true;
    }

    /// <summary>
    /// Returns a string representation of this strikeout annotation.
    /// </summary>
    /// <returns>A string containing the annotation type.</returns>
    public override string ToString()
    {
        if (Contents != null)
        {
            return $"StrikeOut Annotation: {Contents}";
        }

        return "StrikeOut Annotation";
    }
}
