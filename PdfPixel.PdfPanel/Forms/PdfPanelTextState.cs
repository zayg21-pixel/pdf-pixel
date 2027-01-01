namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// A text with the caret and the selection at one moment of editing.
/// </summary>
internal sealed class PdfPanelTextState
{
    /// <summary>
    /// Initializes a new state.
    /// </summary>
    public PdfPanelTextState(string text, int anchorIndex, int caretIndex)
    {
        Text = text;
        AnchorIndex = anchorIndex;
        CaretIndex = caretIndex;
    }

    /// <summary>
    /// The text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Index in the text of the end of the selection that stays in place.
    /// </summary>
    public int AnchorIndex { get; }

    /// <summary>
    /// Index in the text of the caret.
    /// </summary>
    public int CaretIndex { get; }
}
