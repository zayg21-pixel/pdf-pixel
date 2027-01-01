using PdfPixel.Annotations;
using System;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// An annotation of a page with the version of what it draws.
/// </summary>
internal sealed class PdfPanelAnnotation
{
    /// <summary>
    /// Initializes the first version of <paramref name="pageAnnotation"/>.
    /// </summary>
    public PdfPanelAnnotation(PdfPageAnnotation pageAnnotation) => PageAnnotation = pageAnnotation ?? throw new ArgumentNullException(nameof(pageAnnotation));

    /// <summary>
    /// Gets the annotation.
    /// </summary>
    public PdfPageAnnotation PageAnnotation { get; }

    /// <summary>
    /// Gets the version of what the annotation draws.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>
    /// Starts a new version. Called after the page's annotations are recorded again, so that no new version is ever drawn
    /// from an old recording.
    /// </summary>
    public void UpdateVersion() => Version++;
}
