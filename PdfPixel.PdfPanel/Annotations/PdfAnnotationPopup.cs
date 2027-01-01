using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// Contains information about an annotation popup.
/// </summary>
public class PdfAnnotationPopup
{
    // Distance in device pixels the hover area reaches beyond what is drawn.
    private const float HoverTolerance = 3f;

    // Distance in device pixels a curve of the hover area may stray from the true curve when hit-testing.
    private const float HoverFlatteningTolerance = 0.25f;

    private readonly PdfPanelDocument _panelDocument;

    /// <summary>
    /// Initializes the popup of <paramref name="panelAnnotation"/>.
    /// </summary>
    internal PdfAnnotationPopup(PdfPanelDocument panelDocument, PdfPanelAnnotation panelAnnotation, PdfAnnotationMessage[] messages)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        PanelAnnotation = panelAnnotation ?? throw new ArgumentNullException(nameof(panelAnnotation));
        Messages = messages ?? throw new ArgumentNullException(nameof(messages));
    }

    /// <summary>
    /// The page-bound annotation this popup represents.
    /// </summary>
    public PdfPageAnnotation PageAnnotation => PanelAnnotation.PageAnnotation;

    /// <summary>
    /// The annotation of the panel's page this popup represents.
    /// </summary>
    internal PdfPanelAnnotation PanelAnnotation { get; }

    /// <summary>
    /// Whether this annotation accepts pointer interaction (hit-testing, cursor change, click).
    /// </summary>
    public bool IsInteractive
    {
        get
        {
            PdfAnnotation annotation = PageAnnotation.Content;
            PdfOptionalContentStates? optionalContentStates = _panelDocument.OptionalContentStates;

            return annotation.IsInteractive()
                && (annotation.OptionalContent == null
                    || optionalContentStates == null
                    || optionalContentStates.IsVisible(annotation.OptionalContent));
        }
    }

    /// <summary>
    /// Thread of annotation messages (from oldest to newest).
    /// First message is the root annotation, subsequent messages are replies in chronological order.
    /// </summary>
    public IReadOnlyList<PdfAnnotationMessage> Messages { get; }

    /// <summary>
    /// Gets whether <paramref name="pdfPoint"/>, in PDF coordinates, is over the annotation or its bubble at the given
    /// scale and the scale of a zoom of 100%. Used for hit-testing.
    /// </summary>
    public bool HitTest(in PdfPoint pdfPoint, float scale, float referenceScale)
        => IsOverContent(pdfPoint, scale, referenceScale) || IsOverBubble(pdfPoint, scale, referenceScale);

    /// <summary>
    /// Gets whether <paramref name="pdfPoint"/>, in PDF coordinates, is over the annotation itself, not its bubble, at the
    /// given scale and the scale of a zoom of 100%.
    /// </summary>
    public bool IsOverContent(in PdfPoint pdfPoint, float scale, float referenceScale)
    {
        PdfAnnotation annotation = PageAnnotation.Content;
        PdfPoint annotationPoint = ToAnnotationPoint(pdfPoint, scale, referenceScale);
        float displayScale = (annotation.IsNoZoom()) ? referenceScale : scale;
        float annotationScale = displayScale * PageAnnotation.Page.UserUnit;
        float tolerance = HoverTolerance / annotationScale;

        return PageAnnotation.GetHoverPath(tolerance).Contains(annotationPoint, HoverFlatteningTolerance / annotationScale);
    }

    /// <summary>
    /// Gets whether <paramref name="pdfPoint"/>, in PDF coordinates, is over the bubble of the annotation at the given
    /// scale and the scale of a zoom of 100%; never when it shows none.
    /// </summary>
    public bool IsOverBubble(in PdfPoint pdfPoint, float scale, float referenceScale)
    {
        PdfRectangle? bubbleRectangle = GetBubbleRectangle(scale, referenceScale);

        return bubbleRectangle != null && bubbleRectangle.Value.Contains(GetPanelPage().PdfToPageMatrix.MapPoint(pdfPoint));
    }

    /// <summary>
    /// Returns the square the bubble of the annotation fills at the given scale and the scale of a zoom of 100%, in the
    /// page's content coordinates: the same size on screen at every scale and inside the page, for the host to draw the
    /// bubble upright in; <see langword="null"/> when the annotation shows none or is hidden.
    /// </summary>
    public PdfRectangle? GetBubbleRectangle(float scale, float referenceScale)
    {
        PdfAnnotation annotation = PageAnnotation.Content;

        if (!annotation.ShouldDisplayBubble() || !annotation.IsVisible(isActive: false))
        {
            return null;
        }

        PdfPanelPage page = GetPanelPage();
        PdfPoint anchor = annotation.ContentStart;
        PdfMatrix bubbleToPage = annotation.GetBubbleMatrix(anchor, scale, referenceScale, page.Rotation, PageAnnotation.Page.CropBox)
            .PostConcat(annotation.GetDisplayMatrix(scale, referenceScale, page.Rotation))
            .PostConcat(page.PdfToPageMatrix);

        return bubbleToPage.MapRect(PdfAnnotationExtensions.GetBubbleRectangle(anchor));
    }

    /// <summary>
    /// Returns the matrix from the space the annotation is drawn in to page space, at the given scale and the scale of a
    /// zoom of 100%.
    /// </summary>
    internal PdfMatrix GetAnnotationToPageMatrix(float scale, float referenceScale)
    {
        PdfPanelPage page = GetPanelPage();

        return PageAnnotation.Content.GetDisplayMatrix(scale, referenceScale, page.Rotation).PostConcat(page.PdfToPageMatrix);
    }

    /// <summary>
    /// Returns the matrix from the space the field of a widget is drawn upright in to page space, at the given scale and
    /// the scale of a zoom of 100%.
    /// </summary>
    internal PdfMatrix GetUprightToPageMatrix(float scale, float referenceScale)
    {
        PdfMatrix annotationToPage = GetAnnotationToPageMatrix(scale, referenceScale);

        if (PageAnnotation.Content is PdfWidgetAnnotation widget)
        {
            return widget.UprightMatrix.PostConcat(annotationToPage);
        }
        else
        {
            return annotationToPage;
        }
    }

    /// <summary>
    /// Returns <paramref name="pdfPoint"/> in the space the annotation is drawn in at the given scale and the scale of a
    /// zoom of 100%.
    /// </summary>
    private PdfPoint ToAnnotationPoint(in PdfPoint pdfPoint, float scale, float referenceScale)
    {
        PdfMatrix displayMatrix = PageAnnotation.Content.GetDisplayMatrix(scale, referenceScale, GetPanelPage().Rotation);

        return displayMatrix.Invert().MapPoint(pdfPoint);
    }

    private PdfPanelPage GetPanelPage() => _panelDocument.Pages[PageAnnotation.Page.PageNumber - 1];
}
