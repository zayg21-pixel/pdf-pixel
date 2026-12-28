using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides the position and time of an event of <see cref="PdfPanelTouch"/>.
/// </summary>
public class PdfPanelTouchEventArgs : EventArgs
{
    /// <summary>
    /// Initializes the event args with the position and time of the touch.
    /// </summary>
    public PdfPanelTouchEventArgs(in PdfPanelPointerPosition position, ref readonly TimeSpan time)
    {
        Position = position;
        Time = time;
    }

    /// <summary>
    /// Position of the touch, the center of the fingers when there are several.
    /// </summary>
    public PdfPanelPointerPosition Position { get; }

    /// <summary>
    /// Time of the touch, on the clock of the host.
    /// </summary>
    public TimeSpan Time { get; }

    /// <summary>
    /// Whether a subscriber has handled the event.
    /// </summary>
    public bool IsHandled { get; set; }
}
