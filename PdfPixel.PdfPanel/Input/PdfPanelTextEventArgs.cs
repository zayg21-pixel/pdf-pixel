using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides the text for <see cref="PdfPanelInput.TextEntered"/>.
/// </summary>
public sealed class PdfPanelTextEventArgs : EventArgs
{
    /// <summary>
    /// Initializes the event args with the entered text.
    /// </summary>
    public PdfPanelTextEventArgs(string text) => Text = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>
    /// Text that was entered.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Whether a subscriber has handled the event.
    /// </summary>
    public bool IsHandled { get; set; }
}
