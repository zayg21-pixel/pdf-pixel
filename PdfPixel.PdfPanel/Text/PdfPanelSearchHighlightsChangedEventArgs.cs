using System;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Data for <see cref="PdfPanelSearch.HighlightsChanged"/>: the page whose search match strips changed.
/// </summary>
public sealed class PdfPanelSearchHighlightsChangedEventArgs : EventArgs
{
    internal PdfPanelSearchHighlightsChangedEventArgs(int pageNumber) => PageNumber = pageNumber;

    /// <summary>
    /// Gets the number of the page whose search match strips changed.
    /// </summary>
    public int PageNumber { get; }
}
