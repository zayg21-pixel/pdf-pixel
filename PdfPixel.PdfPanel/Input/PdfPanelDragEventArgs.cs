namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides pointer data for the drag events of <see cref="PdfPanelInput"/>.
/// </summary>
public sealed class PdfPanelDragEventArgs : PdfPanelPointerEventArgs
{
    /// <summary>
    /// Initializes the event args with the position the drag started at, the current pointer position and the number
    /// of clicks the press is part of.
    /// </summary>
    public PdfPanelDragEventArgs(in PdfPanelPointerPosition startPosition, in PdfPanelPointerPosition position, int clickCount)
        : base(position, clickCount)
    {
        StartPosition = startPosition;
    }

    /// <summary>
    /// Position the drag started at.
    /// </summary>
    public PdfPanelPointerPosition StartPosition { get; }
}
