using System;

namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// Data for <see cref="PdfPanelAnnotations.AnnotationsLoaded"/>.
/// </summary>
public sealed class PdfPanelAnnotationsLoadedEventArgs : EventArgs
{
    internal PdfPanelAnnotationsLoadedEventArgs(int pageNumber) => PageNumber = pageNumber;

    /// <summary>
    /// 1-based page number whose annotations were loaded.
    /// </summary>
    public int PageNumber { get; }
}
