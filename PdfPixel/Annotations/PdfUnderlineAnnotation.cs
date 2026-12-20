using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF underline annotation.
/// </summary>
public class PdfUnderlineAnnotation : PdfTextMarkupAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfUnderlineAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this underline annotation.</param>
    internal PdfUnderlineAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.Underline)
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
                const float baselineOffset = 1.3f;

                (PdfMatrix lineMatrix, float halfLength, float height) = GetBaselineFrame(quad);
                float offset = MathF.Sign(height) * baselineOffset;

                PdfPathBuilder linePath = new(lineMatrix);
                linePath.MoveTo(-halfLength, offset);
                linePath.LineTo(halfLength, offset);
                processor.Process(new DrawPathCommand(linePath.ToPath(), paint));
            }
        }

        return true;
    }

    /// <summary>
    /// Returns a string representation of this underline annotation.
    /// </summary>
    /// <returns>A string containing the annotation type.</returns>
    public override string ToString()
    {
        if (Contents != null)
        {
            return $"Underline Annotation: {Contents}";
        }

        return "Underline Annotation";
    }
}
