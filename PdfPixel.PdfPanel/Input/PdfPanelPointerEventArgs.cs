using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides pointer data for the pointer events of <see cref="PdfPanelInput"/>.
/// </summary>
public class PdfPanelPointerEventArgs : EventArgs
{
    /// <summary>
    /// Initializes the event args with the pointer position and the number of clicks the press is part of.
    /// </summary>
    public PdfPanelPointerEventArgs(in PdfPanelPointerPosition position, int clickCount)
    {
        Position = position;
        ClickCount = clickCount;
    }

    /// <summary>
    /// Pointer position.
    /// </summary>
    public PdfPanelPointerPosition Position { get; }

    /// <summary>
    /// Number of clicks in quick succession the last press is part of: 2 for a double-click.
    /// </summary>
    public int ClickCount { get; }

    /// <summary>
    /// Whether a subscriber has handled the event.
    /// </summary>
    public bool IsHandled { get; set; }

    /// <summary>
    /// Cursor shape a subscriber requests for <see cref="Position"/>.
    /// </summary>
    public PdfPanelCursor Cursor { get; set; }
}
