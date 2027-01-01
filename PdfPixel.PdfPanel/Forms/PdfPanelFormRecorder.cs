using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Records the widgets of form fields again after their values changed.
/// </summary>
internal sealed class PdfPanelFormRecorder
{
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPanelDocument _panelDocument;

    /// <summary>
    /// Initializes a new instance for the fields of <paramref name="panelDocument"/>.
    /// </summary>
    public PdfPanelFormRecorder(PdfPanelDocument panelDocument) => _panelDocument = panelDocument;

    /// <summary>
    /// Records the pages with a widget of <paramref name="field"/> again, or of any field when it is
    /// <see langword="null"/>, and starts a new version of these widgets.
    /// </summary>
    public void Redraw(PdfTerminalFormField? field)
    {
        foreach (PdfPanelPage page in _panelDocument.Pages)
        {
            List<PdfPanelAnnotation> widgets = GetWidgets(page, field);

            if (widgets.Count == 0)
            {
                continue;
            }

            RecordAnnotations(page);

            foreach (PdfPanelAnnotation widget in widgets)
            {
                widget.UpdateVersion();
            }
        }
    }

    /// <summary>
    /// Returns the loaded widgets of <paramref name="page"/> that belong to <paramref name="field"/>, or to any field when
    /// it is <see langword="null"/>.
    /// </summary>
    private static List<PdfPanelAnnotation> GetWidgets(PdfPanelPage page, PdfTerminalFormField? field)
    {
        List<PdfPanelAnnotation> widgets = [];
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.CacheEntry.Annotations;

        if (pageAnnotations == null)
        {
            return widgets;
        }

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            if (panelAnnotation.PageAnnotation.Content is PdfWidgetAnnotation { Field: not null } widget
                && (field == null || widget.Field == field))
            {
                widgets.Add(panelAnnotation);
            }
        }

        return widgets;
    }

    private void RecordAnnotations(PdfPanelPage page)
    {
        using PdfNonYieldingExecutionObserver observer = new();

        lock (_panelDocument.DocumentLocker)
        {
            PdfPageCacheEntryItem annotationContent = page.CacheEntry.AnnotationContent;

            // Without a recording, the worker records the page when it next needs it.
            if (annotationContent.ContentCommandRecording.HasContent)
            {
                PdfCommandRecorder? recording = _panelDocument.Document.GetAnnotationRecording(page.PageNumber, RenderingParameters, observer);
                annotationContent.UpdateContentCommandRecording(recording);
            }
        }
    }
}
