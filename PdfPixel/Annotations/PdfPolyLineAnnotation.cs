using PdfPixel.Annotations.Parsing;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF polyline annotation.
/// </summary>
public class PdfPolyLineAnnotation : PdfOpenLineAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfPolyLineAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this polyline annotation.</param>
    internal PdfPolyLineAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.PolyLine)
    {
        Vertices = annotationObject.Dictionary.GetArray(PdfTokens.VerticesKey).GetPoints();
        Path = PdfAnnotationGeometryParser.ParsePath(annotationObject.Dictionary.GetArray(PdfTokens.PathKey));

        if (Path != null)
        {
            DrawingPath = Path;
        }
        else
        {
            DrawingPath = PdfAnnotationGeometry.CreatePolylinePath(Vertices);
        }

        BorderEffect = PdfAnnotationBorderParser.ParseBorderEffect(annotationObject.Dictionary.GetDictionary(PdfTokens.BorderEffectKey));
    }

    /// <summary>
    /// Gets the vertices array containing coordinates of the polyline vertices.
    /// </summary>
    public PdfPoint[] Vertices { get; }

    /// <summary>
    /// Gets the polyline built from path operators, PDF 2.0, or null when absent or malformed.
    /// </summary>
    public PdfPath? Path { get; }

    /// <summary>
    /// Gets the parsed border effect (BE entry).
    /// </summary>
    public PdfAnnotationBorderEffect BorderEffect { get; }

    /// <summary>
    /// Gets the polyline that is drawn: <see cref="Path"/> when present, otherwise <see cref="Vertices"/>.
    /// Null when neither defines a polyline.
    /// </summary>
    internal override PdfPath? DrawingPath { get; }

    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        if (DrawingPath == null)
        {
            return;
        }

        PdfPaint? linePaint = PdfAnnotationPaintFactory.ResolvePaint(Color);

        if (linePaint != null)
        {
            processor.Process(new DrawPathCommand(DrawingPath, PdfAnnotationPaintFactory.CreateStrokePaint(linePaint, StrokeStyle)));
        }

        DrawLineEndings(processor, linePaint);
    }

    /// <summary>
    /// Returns a string representation of this polyline annotation.
    /// </summary>
    /// <returns>A string containing the annotation type.</returns>
    public override string ToString()
    {
        if (Contents != null)
        {
            return $"PolyLine Annotation: {Contents}";
        }

        return "PolyLine Annotation";
    }
}
