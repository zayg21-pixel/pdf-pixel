using PdfPixel.Actions;
using PdfPixel.Annotations.Parsing;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Navigation;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;

namespace PdfPixel.Annotations;

/// <summary>
/// Represents a PDF link annotation.
/// </summary>
public class PdfLinkAnnotation : PdfAnnotation, IPdfActivationActionHost
{
    private const float HighlightLineWidth = 1f;

    private static readonly PdfPaint PushHighlightPaint = PdfAnnotationPaintFactory.CreateStrokePaint(PdfAnnotationPaintFactory.CreatePaint(PdfColors.GrayBlack), HighlightLineWidth);

    private readonly PdfPath _activePath;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfLinkAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this link annotation.</param>
    internal PdfLinkAnnotation(PdfObject annotationObject)
        : base(annotationObject, PdfAnnotationSubType.Link)
    {
        Destination = annotationObject.Dictionary.Document.Destinations.Parse(annotationObject.Dictionary, PdfTokens.DestKey);

        Action = PdfAction.GetAction(annotationObject.Dictionary, PdfTokens.AKey);

        HighlightMode = annotationObject.Dictionary.GetNameOrDefault(PdfTokens.HighlightModeKey).AsEnum<PdfLinkHighlightMode>();
        PdfQuadrilateral[] quadPoints = PdfAnnotationGeometryParser.ParseQuadrilaterals(annotationObject.Dictionary.GetArray(PdfTokens.QuadPointsKey));

        if (AreWithinRectangle(Rectangle, quadPoints))
        {
            PdfPathBuilder activePath = new();
            activePath.AddQuadrilaterals(quadPoints);

            Quadrilaterals = quadPoints;
            _activePath = activePath.ToPath();
        }
        else
        {
            PdfQuadrilateral rectangleCorners = new(
                new PdfPoint(Rectangle.Right, Rectangle.Top),
                new PdfPoint(Rectangle.Left, Rectangle.Top),
                new PdfPoint(Rectangle.Left, Rectangle.Bottom),
                new PdfPoint(Rectangle.Right, Rectangle.Bottom));

            Quadrilaterals = new PdfQuadrilateral[] { rectangleCorners };
            _activePath = PdfAnnotationGeometry.CreateRectanglePath(Rectangle, BorderStyle);
        }
    }

    /// <inheritdoc />
    public override PdfAnnotationVisualStateKind SupportedStates
    {
        get
        {
            if (HighlightMode == PdfLinkHighlightMode.None)
            {
                return base.SupportedStates;
            }

            return base.SupportedStates | PdfAnnotationVisualStateKind.Down;
        }
    }

    /// <inheritdoc/>
    public override PdfPoint ContentStart => Quadrilaterals[0].Third;

    /// <summary>
    /// Gets the quadrilaterals the link is active in, e.g. one per line of a link spanning two lines of text. A
    /// single quadrilateral of the rectangle when the link has none, or when any of them lies outside
    /// <see cref="PdfAnnotation.Rectangle"/>.
    /// </summary>
    public PdfQuadrilateral[] Quadrilaterals { get; }

    /// <summary>
    /// Gets the destination (/Dest) shown when the annotation is activated, resolved by this document's
    /// <see cref="PdfDestinationResolver"/>. Null if the link uses an Action instead; per PDF spec a link
    /// carries either a Dest or an A entry.
    /// </summary>
    public PdfDestination? Destination { get; }

    /// <inheritdoc />
    public PdfAction? Action { get; }

    /// <summary>
    /// Gets the highlight mode that specifies the visual effect to use when the link is activated.
    /// </summary>
    public PdfLinkHighlightMode HighlightMode { get; }

    /// <summary>
    /// Gets the active area, <see cref="Quadrilaterals"/> when every quadrilateral lies within
    /// <see cref="PdfAnnotation.Rectangle"/>, otherwise the rectangle, grown by <paramref name="tolerance"/>.
    /// </summary>
    /// <param name="tolerance">Distance the hover area reaches beyond what is drawn.</param>
    internal override PdfPath GetHoverPath(float tolerance) => _activePath.Inflate(tolerance);

    internal override void RenderFallback(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(Color);

        if (StrokeStyle.LineWidth > 0 && borderPaint != null)
        {
            DrawBorder(processor, PdfAnnotationPaintFactory.CreateStrokePaint(borderPaint, GetInsideStrokeStyle(StrokeStyle)));
        }
    }

    /// <summary>
    /// Draws the link, with the effect of <see cref="HighlightMode"/> over it while it is pressed and has no down
    /// appearance.
    /// </summary>
    private protected override void DrawContent(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfAnnotationVisualStateKind visualStateKind,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        base.DrawContent(processor, page, visualStateKind, renderer, renderingParameters, observer);

        if (visualStateKind == PdfAnnotationVisualStateKind.Down && (base.SupportedStates & PdfAnnotationVisualStateKind.Down) == 0)
        {
            DrawHighlight(processor);
        }
    }

    private void DrawHighlight(IPdfCommandProcessor processor)
    {
        switch (HighlightMode)
        {
            case PdfLinkHighlightMode.Invert:
            {
                processor.Process(new DrawPathCommand(_activePath, PdfAnnotationPaintFactory.CreateInvertFillPaint()));
                break;
            }
            case PdfLinkHighlightMode.Outline:
            {
                PdfStrokeStyle outlineStyle = (StrokeStyle.LineWidth > 0) ? StrokeStyle : new PdfStrokeStyle();
                DrawBorder(processor, PdfAnnotationPaintFactory.CreateInvertStrokePaint(GetInsideStrokeStyle(outlineStyle)));
                break;
            }
            case PdfLinkHighlightMode.Push:
            {
                Push(processor, StrokeStyle.LineWidth);
                break;
            }
        }
    }

    /// <summary>
    /// Strokes the border inside the active area with <paramref name="paint"/>, whose line is twice the border width:
    /// the outline of the area, or only the bottom edge of every quadrilateral for the underline border style,
    /// clipped to the area.
    /// </summary>
    private void DrawBorder(IPdfCommandProcessor processor, PdfPaint paint)
    {
        PdfPath borderPath = _activePath;

        if (BorderStyle?.StyleType == PdfAnnotationBorderStyleType.Underline)
        {
            PdfPathBuilder underlinePath = new();

            foreach (PdfQuadrilateral quadrilateral in Quadrilaterals)
            {
                underlinePath.MoveTo(quadrilateral.First);
                underlinePath.LineTo(quadrilateral.Second);
            }

            borderPath = underlinePath.ToPath();
        }

        processor.Process(SaveStateCommand.Instance);
        processor.ClipPath(_activePath);
        processor.Process(new DrawPathCommand(borderPath, paint));
        processor.Process(RestoreStateCommand.Instance);
    }

    /// <summary>
    /// Returns <paramref name="strokeStyle"/> with twice its line width, so that the half left inside the clip of
    /// <see cref="DrawBorder"/> is the border width.
    /// </summary>
    private static PdfStrokeStyle GetInsideStrokeStyle(PdfStrokeStyle strokeStyle) => strokeStyle.WithLineWidth(strokeStyle.LineWidth * 2f);

    /// <summary>
    /// Draws lines along the left and top inside every active quadrilateral, inset by <paramref name="borderWidth"/>
    /// plus half the line, ending <paramref name="borderWidth"/> short of the bottom and right edges.
    /// </summary>
    private void Push(IPdfCommandProcessor processor, float borderWidth)
    {
        float lineInset = borderWidth + (HighlightLineWidth / 2);
        PdfPathBuilder pushPath = new();

        foreach (PdfQuadrilateral quadrilateral in Quadrilaterals)
        {
            PdfAnnotationGeometry.AddInsetLeftTopEdges(pushPath, quadrilateral, lineInset, borderWidth);
        }

        processor.Process(new DrawPathCommand(pushPath.ToPath(), PushHighlightPaint));
    }

    /// <summary>
    /// Whether <paramref name="quadrilaterals"/> define the active area: there is at least one and every one lies
    /// within <paramref name="rectangle"/>.
    /// </summary>
    private static bool AreWithinRectangle(in PdfRectangle rectangle, PdfQuadrilateral[] quadrilaterals)
    {
        if (quadrilaterals.Length == 0)
        {
            return false;
        }

        foreach (PdfQuadrilateral quadrilateral in quadrilaterals)
        {
            if (!rectangle.Contains(quadrilateral.Bounds))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns a string representation of this link annotation.
    /// </summary>
    /// <returns>A string containing the annotation type and destination or URI.</returns>
    public override string ToString()
    {
        if (Action is PdfUriAction uriAction && uriAction.Uri != null)
        {
            return $"Link Annotation: {uriAction.Uri}";
        }

        if (Action != null)
        {
            return $"Link Annotation: {Action.ActionType} Action";
        }

        return "Link Annotation";
    }
}
