namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Layers of the user interface graphics of a page, in draw order.
/// </summary>
internal enum PdfPanelGraphicsLayer
{
    /// <summary>
    /// Highlights of the search matches.
    /// </summary>
    SearchMatches,

    /// <summary>
    /// Highlight of the text selection.
    /// </summary>
    Selection,

    /// <summary>
    /// Border of the selected content.
    /// </summary>
    ContentSelection,

    /// <summary>
    /// Graphics of the application (<see cref="PdfPanelGraphics.OnPageRendering"/>).
    /// </summary>
    Application,

    /// <summary>
    /// Bubbles of the annotations with content to show.
    /// </summary>
    Bubbles,

    /// <summary>
    /// Graphics of form editing.
    /// </summary>
    Forms,

    /// <summary>
    /// Text caret.
    /// </summary>
    Caret
}
