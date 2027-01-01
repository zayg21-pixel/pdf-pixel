namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Kinds of changes to a text. Changes of one kind in a row are undone together.
/// </summary>
internal enum PdfPanelTextChange
{
    /// <summary>
    /// Text typed at the caret.
    /// </summary>
    Typing,

    /// <summary>
    /// A character removed before the caret.
    /// </summary>
    Backspace,

    /// <summary>
    /// A character removed after the caret.
    /// </summary>
    Delete
}
