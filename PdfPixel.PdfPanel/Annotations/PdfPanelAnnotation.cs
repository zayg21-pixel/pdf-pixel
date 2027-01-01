using PdfPixel.Annotations;
using PdfPixel.PdfPanel.Input;
using System;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// An annotation of a page with what the panel draws it by: its kind, the pointer state over it and the version of what
/// it draws.
/// </summary>
internal sealed class PdfPanelAnnotation
{
    /// <summary>
    /// Initializes the first version of <paramref name="pageAnnotation"/>.
    /// </summary>
    public PdfPanelAnnotation(PdfPageAnnotation pageAnnotation)
    {
        PageAnnotation = pageAnnotation ?? throw new ArgumentNullException(nameof(pageAnnotation));
        Kind = (pageAnnotation.Content.IsDynamic()) ? PdfPanelAnnotationKind.Dynamic : PdfPanelAnnotationKind.Static;
    }

    /// <summary>
    /// Gets the annotation.
    /// </summary>
    public PdfPageAnnotation PageAnnotation { get; }

    /// <summary>
    /// Gets or sets how the panel draws the annotation. A static annotation stays static: the worker reads it at any time.
    /// </summary>
    public PdfPanelAnnotationKind Kind { get; set; }

    /// <summary>
    /// Gets or sets the state of the pointer over the annotation or its bubble.
    /// </summary>
    public PdfPanelPointerState PointerState { get; set; }

    /// <summary>
    /// Gets or sets whether the pointer is over the annotation itself rather than its bubble.
    /// </summary>
    public bool IsPointerOverContent { get; set; }

    /// <summary>
    /// Gets the version of what the annotation draws.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Starts a new version. Called after the page's annotations are recorded again, so that no new version is ever drawn
    /// from an old recording.
    /// </summary>
    public void UpdateVersion() => Version++;

    /// <summary>
    /// Returns the state the annotation is drawn in at the given scale, the scale of a zoom of 100% and the page rotation
    /// in degrees.
    /// </summary>
    public PdfAnnotationState GetState(float scale, float referenceScale, int rotation)
    {
        PdfAnnotation annotation = PageAnnotation.Content;
        var visualState = PdfAnnotationVisualStateKind.Normal;

        if ((annotation.SupportedStates & (PdfAnnotationVisualStateKind.Rollover | PdfAnnotationVisualStateKind.Down)) != 0)
        {
            visualState = PdfAnnotationExtensions.GetVisualState(PointerState);
        }

        return new PdfAnnotationState(
            visualState,
            annotation.GetDisplayMatrix(scale, referenceScale, rotation),
            isHidden: !annotation.IsVisible(IsPointerOverContent),
            Version);
    }
}
