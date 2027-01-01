using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
using System;

namespace PdfPixel.PdfPanel.Scrolling;

/// <summary>
/// Scrolls and zooms a panel with the mouse wheel of its <see cref="PdfPanelContext.Input"/> and the gestures of its
/// <see cref="PdfPanelContext.Touch"/> no earlier subscriber handled, and keeps scrolling after a quick pan, slowing down. It sets the offsets and the scale of the context only,
/// so the host synchronizes and renders the context after each of them and each <see cref="Advance"/>.
/// </summary>
public sealed class PdfPanelScroller
{
    /// <summary>
    /// Speed below which a pan ends without movement, in panel pixels per second at a display scale of 100%.
    /// </summary>
    private const float MinimumStartSpeed = 250f;

    /// <summary>
    /// Speed below which a movement ends, in panel pixels per second at a display scale of 100%.
    /// </summary>
    private const float MinimumSpeed = 20f;

    /// <summary>
    /// Highest speed of a movement, in panel pixels per second at a display scale of 100%.
    /// </summary>
    private const float MaximumSpeed = 8000f;

    /// <summary>
    /// Time in seconds in which a movement slows down to 37% of its speed.
    /// </summary>
    private const float SlowdownTime = 0.5f;

    private const float DoubleTapScaleFactor = 2f;

    private readonly PdfPanelContext _context;
    private PdfPoint _velocity;
    private TimeSpan _lastTime;

    /// <summary>
    /// Initializes the scroller of <paramref name="context"/> and subscribes it to the mouse wheel and the gestures.
    /// </summary>
    public PdfPanelScroller(PdfPanelContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));

        _context.Input.Scrolled += OnScrolled;
        _context.Touch.Pressed += OnPressed;
        _context.Touch.DoubleTapped += OnDoubleTapped;
        _context.Touch.PanMoved += OnPanMoved;
        _context.Touch.PanEnded += OnPanEnded;
        _context.Touch.Pinched += OnPinched;
    }

    /// <summary>
    /// Whether the panel scrolls on its own. While it does, the host calls <see cref="Advance"/> for each frame.
    /// </summary>
    public bool IsMoving { get; private set; }

    /// <summary>
    /// Starts scrolling on its own, as after a pan.
    /// </summary>
    /// <param name="velocity">
    /// Speed the content moves at along each axis, in panel pixels per second: positive to the right and down.
    /// </param>
    /// <param name="time">Time of the start, on the clock of <see cref="Advance"/>.</param>
    public void Start(in PdfPoint velocity, ref readonly TimeSpan time)
    {
        float speed = PdfPoint.Distance(PdfPoint.Empty, velocity);

        if (speed < ToPanelSpeed(MinimumStartSpeed))
        {
            Stop();
            return;
        }

        float factor = Math.Min(1, ToPanelSpeed(MaximumSpeed) / speed);

        _velocity = new PdfPoint(velocity.X * factor, velocity.Y * factor);
        _lastTime = time;
        IsMoving = true;
    }

    /// <summary>
    /// Stops scrolling on its own.
    /// </summary>
    public void Stop()
    {
        _velocity = PdfPoint.Empty;
        IsMoving = false;
    }

    /// <summary>
    /// Moves the offsets of the context to where they are at <paramref name="time"/>, stopping at the edges of the
    /// content.
    /// </summary>
    /// <param name="time">Time of the frame, on the clock the touches are reported with.</param>
    public void Advance(ref readonly TimeSpan time)
    {
        if (!IsMoving || time <= _lastTime)
        {
            return;
        }

        var slowdown = (float)Math.Exp(-(time - _lastTime).TotalSeconds / SlowdownTime);
        float distanceFactor = SlowdownTime * (1 - slowdown);
        _lastTime = time;

        float horizontalOffset = _context.HorizontalOffset - (_velocity.X * distanceFactor);
        float verticalOffset = _context.VerticalOffset - (_velocity.Y * distanceFactor);

        _context.HorizontalOffset = ClampOffset(horizontalOffset, _context.ExtentWidth, _context.PanelWidth);
        _context.VerticalOffset = ClampOffset(verticalOffset, _context.ExtentHeight, _context.PanelHeight);

        _velocity = new PdfPoint(
            (horizontalOffset == _context.HorizontalOffset) ? _velocity.X * slowdown : 0,
            (verticalOffset == _context.VerticalOffset) ? _velocity.Y * slowdown : 0);

        if (PdfPoint.Distance(PdfPoint.Empty, _velocity) < ToPanelSpeed(MinimumSpeed))
        {
            Stop();
        }
    }

    private void OnPressed(object? sender, PdfPanelTouchEventArgs args)
    {
        if (IsMoving)
        {
            Stop();
            args.IsHandled = true;
        }
    }

    private void OnScrolled(object? sender, PdfPanelScrollEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        args.IsHandled = true;
        _context.HorizontalOffset += args.HorizontalDistance;
        _context.VerticalOffset += args.VerticalDistance;
    }

    private void OnDoubleTapped(object? sender, PdfPanelTouchEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        args.IsHandled = true;

        if (_context.AutoScaleMode == PdfPanelAutoScaleMode.ScaleToWidth)
        {
            PdfPoint center = args.Position.PanelPosition;
            _context.Zoom(_context.Scale * DoubleTapScaleFactor, center.X, center.Y);
        }
        else
        {
            _context.AutoScaleMode = PdfPanelAutoScaleMode.ScaleToWidth;
        }
    }

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        args.IsHandled = true;
        _context.HorizontalOffset -= args.Translation.X;
        _context.VerticalOffset -= args.Translation.Y;
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        args.IsHandled = true;

        TimeSpan time = args.Time;
        Start(args.Velocity, in time);
    }

    private void OnPinched(object? sender, PdfPanelPinchEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        args.IsHandled = true;

        PdfPoint center = args.Position.PanelPosition;
        _context.Zoom(_context.Scale * args.ScaleFactor, center.X, center.Y);
    }

    private float ToPanelSpeed(float speed) => speed * _context.ReferenceScale / PdfPanelContext.DefaultReferenceScale;

    private static float ClampOffset(float offset, float extent, float panelSize)
        => Math.Max(0, Math.Min(offset, extent - panelSize));
}
