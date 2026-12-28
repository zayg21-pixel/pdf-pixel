using Microsoft.Maui.Controls;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Scrolling;
using System;
using System.Diagnostics;
using System.Linq;

namespace PdfPixel.PdfPanel.Maui;

/// <summary>
/// Contains the touch input of the panel.
/// </summary>
public partial class MauiPdfPanel
{
    /// <summary>
    /// Number of finger identifiers in each set of fingers.
    /// </summary>
    private const int MaximumFingerCount = 100;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private PdfPanelScroller? _scroller;

    /// <summary>
    /// Number of the set of fingers touching the view. The view does not tell which finger is which, so all of them are
    /// new ones once a finger was added or lifted.
    /// </summary>
    private long _fingerSet;

    private void OnTouchStarted(object? sender, TouchEventArgs e)
    {
        _fingerSet++;
        UpdateTouches(e);
    }

    private void OnTouchMoved(object? sender, TouchEventArgs e) => UpdateTouches(e);

    /// <summary>
    /// Reports that no finger is left when the last one was lifted. The view still lists a lifted finger, so the others
    /// are reported when they move.
    /// </summary>
    private void OnTouchEnded(object? sender, TouchEventArgs e)
    {
        _fingerSet++;

        if (e.Touches.Length == 1)
        {
            TimeSpan time = _clock.Elapsed;
            _context?.Touch.Update([], in time);
            RequestRedraw();
        }
    }

    private void OnTouchCancelled(object? sender, EventArgs e)
    {
        TimeSpan time = _clock.Elapsed;
        _context?.Touch.Cancel(in time);
        RequestRedraw();
    }

    private void UpdateTouches(TouchEventArgs e)
    {
        PdfPanelTouchPoint[] touches = e.Touches
            .Select((touch, index) => new PdfPanelTouchPoint((_fingerSet * MaximumFingerCount) + index, new PdfPoint(touch.X * HostScale, touch.Y * HostScale)))
            .ToArray();

        TimeSpan time = _clock.Elapsed;
        _context?.Touch.Update(touches, in time);
        RequestRedraw();
    }

    /// <summary>
    /// Continues a movement with the next frame once one is drawn.
    /// </summary>
    private void OnPagesDrawn(object? sender, EventArgs e)
    {
        if (_scroller?.IsMoving == true)
        {
            RequestRedraw();
        }
    }
}
