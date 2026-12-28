using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides the change of scale for <see cref="PdfPanelTouch.Pinched"/>.
/// </summary>
public sealed class PdfPanelPinchEventArgs : PdfPanelTouchEventArgs
{
    /// <summary>
    /// Initializes the event args with the center and time of the pinch and its change of scale.
    /// </summary>
    public PdfPanelPinchEventArgs(in PdfPanelPointerPosition position, ref readonly TimeSpan time, float scaleFactor)
        : base(position, in time)
    {
        ScaleFactor = scaleFactor;
    }

    /// <summary>
    /// Factor the distance between the fingers changed by since the previous event.
    /// </summary>
    public float ScaleFactor { get; }
}
