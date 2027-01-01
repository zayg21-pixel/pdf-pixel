using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel;

/// <summary>
/// Represents a page in the PDF document in <see cref="PdfPanelDocument"/>.
/// </summary>
public class PdfPanelPage
{
    private int _rotation;

    internal PdfPanelPage(IPdfPage pdfPage, int pageNumber, PdfPanelDocument panelDocument)
    {
        PdfPage = pdfPage ?? throw new ArgumentNullException(nameof(pdfPage));
        PageNumber = pageNumber;
        PanelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        Label = pdfPage.PageLabel.DecodePdfString();
        CacheEntry = new PdfPageCacheEntry(pageNumber);
        _rotation = (pdfPage.Rotation % 90 == 0) ? pdfPage.Rotation : 0;
    }

    /// <summary>
    /// Number of the page.
    /// </summary>
    public int PageNumber { get; }

    /// <summary>
    /// Human-readable page label (e.g. "iv", "1", "A-1") as defined in the PDF.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Size of the page without rotation, in panel units.
    /// </summary>
    public PdfSize Size => new(PdfPage.CropBox.Width * PdfPage.UserUnit, PdfPage.CropBox.Height * PdfPage.UserUnit);

    /// <summary>
    /// Matrix that maps the PDF coordinates of the page (bottom-left origin, Y-up) to page coordinates (top-left origin,
    /// Y-down, unrotated, in panel units).
    /// </summary>
    public PdfMatrix PdfToPageMatrix
    {
        get
        {
            PdfRectangle cropBox = PdfPage.CropBox;
            float userUnit = PdfPage.UserUnit;

            return PdfMatrix.CreateScaleTranslation(userUnit, -userUnit, -cropBox.Left * userUnit, cropBox.Bottom * userUnit);
        }
    }

    /// <summary>
    /// Clockwise rotation of the page in degrees, normalized to 0-359. Starts at the rotation defined in the PDF.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not a multiple of 90.</exception>
    public int Rotation
    {
        get => _rotation;

        set
        {
            if (value % 90 != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Rotation must be a multiple of 90.");
            }

            _rotation = ((value % 360) + 360) % 360;
        }
    }

    /// <summary>
    /// Collection of annotation popups for this page, or <see langword="null"/> until the page's content is first
    /// produced.
    /// </summary>
    public PdfAnnotationPopup[]? Popups => CacheEntry.Popups;

    /// <summary>
    /// Gets the offset of the page.
    /// Offset is expressed in the scaled panel space (affected by the current zoom factor) and
    /// represents the distance in device pixels from the top-left corner of the content area to
    /// the top-left corner of this page.
    /// </summary>
    public PdfPoint Offset { get; set; }

    /// <summary>
    /// Page of the PDF document this page displays. Property reads are thread-safe;
    /// method calls and stream access must lock <see cref="PdfPanelDocument.DocumentLocker"/>.
    /// </summary>
    public IPdfPage PdfPage { get; }

    /// <summary>
    /// Document this page belongs to.
    /// </summary>
    internal PdfPanelDocument PanelDocument { get; }

    /// <summary>
    /// Content produced for this page.
    /// </summary>
    internal PdfPageCacheEntry CacheEntry { get; }

    /// <summary>
    /// Returns the states that draw only the annotations of <paramref name="kind"/>, at the given scale, the scale of a
    /// zoom of 100% and the page rotation in degrees, or <see langword="null"/> while the annotations are not loaded.
    /// </summary>
    internal PdfAnnotationStates? CreateAnnotationStates(PdfPanelAnnotationKind kind, float scale, float referenceScale, int rotation)
    {
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = CacheEntry.Annotations;

        if (pageAnnotations == null)
        {
            return null;
        }

        Dictionary<PdfAnnotation, PdfAnnotationState> states = [];

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            PdfAnnotation annotation = panelAnnotation.PageAnnotation.Content;
            PdfAnnotationState state;

            if (panelAnnotation.Kind == kind)
            {
                state = panelAnnotation.GetState(scale, referenceScale, rotation);
            }
            else
            {
                // Without the version: a new one changes nothing where the annotation is hidden.
                state = new PdfAnnotationState(PdfAnnotationVisualStateKind.Normal, annotation.GetDisplayMatrix(scale, referenceScale, rotation), isHidden: true, version: 0);
            }

            if (state != PdfAnnotationState.Default)
            {
                states[annotation] = state;
            }
        }

        return new PdfAnnotationStates(states);
    }
}
