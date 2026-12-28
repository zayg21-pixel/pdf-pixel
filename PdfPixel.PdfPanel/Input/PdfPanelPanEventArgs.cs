using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Provides the movement of the fingers for the pan events of <see cref="PdfPanelTouch"/>.
/// </summary>
public sealed class PdfPanelPanEventArgs : PdfPanelTouchEventArgs
{
    /// <summary>
    /// Initializes the event args with the position, time, translation and velocity of the fingers.
    /// </summary>
    public PdfPanelPanEventArgs(in PdfPanelPointerPosition position, ref readonly TimeSpan time, in PdfPoint translation, in PdfPoint velocity)
        : base(position, in time)
    {
        Translation = translation;
        Velocity = velocity;
    }

    /// <summary>
    /// Movement since the previous event of the pan, in panel pixels.
    /// </summary>
    public PdfPoint Translation { get; }

    /// <summary>
    /// Speed the fingers were lifted at along each axis, in panel pixels per second. Zero until the pan ends, and when
    /// they rested before that.
    /// </summary>
    public PdfPoint Velocity { get; }
}
