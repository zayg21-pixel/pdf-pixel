using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides the distance for <see cref="PdfPanelInput.Scrolled"/>.
/// </summary>
public sealed class PdfPanelScrollEventArgs : EventArgs
{
    /// <summary>
    /// Initializes the event args with the distance to scroll by.
    /// </summary>
    public PdfPanelScrollEventArgs(float horizontalDistance, float verticalDistance)
    {
        HorizontalDistance = horizontalDistance;
        VerticalDistance = verticalDistance;
    }

    /// <summary>
    /// Distance to scroll to the right by, in panel pixels; negative to the left.
    /// </summary>
    public float HorizontalDistance { get; }

    /// <summary>
    /// Distance to scroll down by, in panel pixels; negative up.
    /// </summary>
    public float VerticalDistance { get; }

    /// <summary>
    /// Whether a subscriber has handled the event.
    /// </summary>
    public bool IsHandled { get; set; }
}
