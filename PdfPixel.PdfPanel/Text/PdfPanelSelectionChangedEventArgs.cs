using System;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Data for <see cref="PdfPanelText.SelectionChanged"/>: the page whose selection strips changed.
/// </summary>
public sealed class PdfPanelSelectionChangedEventArgs : EventArgs
{
    internal PdfPanelSelectionChangedEventArgs(int pageNumber) => PageNumber = pageNumber;

    /// <summary>
    /// Gets the number of the page whose selection strips changed.
    /// </summary>
    public int PageNumber { get; }
}
