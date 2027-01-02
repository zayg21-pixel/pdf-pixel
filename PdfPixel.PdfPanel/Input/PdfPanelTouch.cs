using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Turns touches into gesture events. A tap is reported to <see cref="PdfPanelContext.Input"/> as a click, after which
/// the pointer stays at the tapped position until the next pan or pinch.
/// </summary>
public sealed class PdfPanelTouch
{
    /// <summary>
    /// Distance a finger travels before a touch becomes a pan, in panel pixels at a display scale of 100%.
    /// </summary>
    private const float MinimumPanDistance = 8f;

    /// <summary>
    /// Distance between the taps of a double tap, in panel pixels at a display scale of 100%.
    /// </summary>
    private const float MaximumDoubleTapDistance = 48f;

    private static readonly TimeSpan MaximumDoubleTapTime = TimeSpan.FromMilliseconds(300);

    private readonly PdfPanelContext _context;
    private readonly PdfPanelVelocityTracker _velocityTracker = new();

    private PdfPanelTouchPoint[] _touches = [];
    private PdfPoint _center;
    private float _spread;
    private PdfPoint _pressPosition;

    /// <summary>
    /// Movement since the press, without the jumps of the center when a finger is added or lifted.
    /// </summary>
    private PdfPoint _movement;
    private bool _isTap;
    private bool _isSecondTap;
    private bool _isPanning;
    private PdfPanelPointerPosition? _lastTapPosition;
    private TimeSpan _lastTapTime;

    internal PdfPanelTouch(PdfPanelContext context) => _context = context;

    /// <summary>
    /// Occurs when the first finger touches the panel. The touch is no tap when the event is handled.
    /// </summary>
    public event EventHandler<PdfPanelTouchEventArgs>? Pressed;

    /// <summary>
    /// Occurs after the second of two quick taps, which is not reported as a click, at the position of the first.
    /// </summary>
    public event EventHandler<PdfPanelTouchEventArgs>? DoubleTapped;

    /// <summary>
    /// Occurs when the fingers start to move, at the position the first one touched the panel.
    /// </summary>
    public event EventHandler<PdfPanelPanEventArgs>? PanStarted;

    /// <summary>
    /// Occurs when the fingers move during a pan.
    /// </summary>
    public event EventHandler<PdfPanelPanEventArgs>? PanMoved;

    /// <summary>
    /// Occurs when the last finger of a pan is lifted.
    /// </summary>
    public event EventHandler<PdfPanelPanEventArgs>? PanEnded;

    /// <summary>
    /// Occurs during a pan when the distance between the fingers changes.
    /// </summary>
    public event EventHandler<PdfPanelPinchEventArgs>? Pinched;

    /// <summary>
    /// Reports the fingers touching the panel, none when the last one is lifted, raising the events for the change since
    /// the previous report. Should be called after any finger touches the panel, moves or is lifted.
    /// </summary>
    /// <param name="touches">The fingers, in any order.</param>
    /// <param name="time">Time of the change, on any clock that never goes back.</param>
    public void Update(in ReadOnlySpan<PdfPanelTouchPoint> touches, ref readonly TimeSpan time)
    {
        PdfPanelTouchPoint[] previousTouches = _touches;
        PdfPoint previousCenter = _center;
        float previousSpread = _spread;

        if (touches.Length == 0)
        {
            Release(in time);
            return;
        }

        _touches = touches.ToArray();
        _center = GetCenter(_touches);
        _spread = GetSpread(_touches, _center);

        if (previousTouches.Length == 0)
        {
            Press(in time);
        }
        else if (!HasSameFingers(previousTouches, _touches))
        {
            _isTap = false;
            _velocityTracker.Start(_movement, in time);
        }
        else
        {
            Move(previousCenter, previousSpread, in time);
        }
    }

    /// <summary>
    /// Ends the touches in progress without a tap, and a pan without velocity. Should be called when the system takes the
    /// touches over.
    /// </summary>
    /// <param name="time">Time of the change, on the clock of <see cref="Update"/>.</param>
    public void Cancel(ref readonly TimeSpan time)
    {
        _isTap = false;
        _velocityTracker.Start(_movement, in time);
        Release(in time);
    }

    private void Press(ref readonly TimeSpan time)
    {
        _pressPosition = _center;
        _movement = PdfPoint.Empty;
        _velocityTracker.Start(_movement, in time);
        _isSecondTap = _lastTapPosition != null
            && time - _lastTapTime <= MaximumDoubleTapTime
            && PdfPoint.Distance(_lastTapPosition.Value.PanelPosition, _center) <= ToPanelDistance(MaximumDoubleTapDistance);

        PdfPanelTouchEventArgs args = new(_context.ResolvePointerPosition(_center), in time);
        Pressed?.Invoke(this, args);
        _isTap = _touches.Length == 1 && !args.IsHandled;
    }

    private void Move(in PdfPoint previousCenter, float previousSpread, ref readonly TimeSpan time)
    {
        PdfPoint translation = new(_center.X - previousCenter.X, _center.Y - previousCenter.Y);

        if (!translation.IsEmpty)
        {
            _movement = new PdfPoint(_movement.X + translation.X, _movement.Y + translation.Y);
            _velocityTracker.Add(_movement, in time);
        }

        if (!_isPanning)
        {
            if (_touches.Length == 1 && PdfPoint.Distance(_pressPosition, _center) < ToPanelDistance(MinimumPanDistance))
            {
                return;
            }

            StartPan(in time);

            if (_touches.Length == 1)
            {
                return;
            }
        }

        PdfPanelPointerPosition position = _context.ResolvePointerPosition(_center);

        if (!translation.IsEmpty)
        {
            PdfPanelPanEventArgs panArgs = new(position, in time, translation, PdfPoint.Empty);
            PanMoved?.Invoke(this, panArgs);
        }

        if (previousSpread > 0 && _spread > 0 && previousSpread != _spread)
        {
            PdfPanelPinchEventArgs pinchArgs = new(position, in time, _spread / previousSpread);
            Pinched?.Invoke(this, pinchArgs);
        }
    }

    private void StartPan(ref readonly TimeSpan time)
    {
        _isPanning = true;
        _isTap = false;
        _lastTapPosition = null;
        _context.Input.PointerPosition = null;

        PdfPanelPanEventArgs args = new(_context.ResolvePointerPosition(_pressPosition), in time, PdfPoint.Empty, PdfPoint.Empty);
        PanStarted?.Invoke(this, args);
    }

    private void Release(ref readonly TimeSpan time)
    {
        bool wasPanning = _isPanning;
        bool wasTap = _isTap;

        _touches = Array.Empty<PdfPanelTouchPoint>();
        _isPanning = false;
        _isTap = false;

        if (wasPanning)
        {
            PdfPanelPanEventArgs args = new(_context.ResolvePointerPosition(_center), in time, PdfPoint.Empty, _velocityTracker.GetVelocity(in time));
            PanEnded?.Invoke(this, args);
        }
        else if (wasTap)
        {
            Tap(in time);
        }
    }

    private void Tap(ref readonly TimeSpan time)
    {
        if (_isSecondTap && _lastTapPosition != null)
        {
            PdfPanelTouchEventArgs args = new(_lastTapPosition.Value, in time);
            _lastTapPosition = null;
            DoubleTapped?.Invoke(this, args);
            return;
        }

        _lastTapPosition = _context.ResolvePointerPosition(_pressPosition);
        _lastTapTime = time;
        Click(_pressPosition);
    }

    private void Click(in PdfPoint position)
    {
        _context.Input.PointerPosition = position;
        _context.Input.PointerClickCount = 1;
        _context.Input.PointerState = PdfPanelButtonState.Default;
        _context.Synchronize();

        _context.Input.PointerState = PdfPanelButtonState.Pressed;
        _context.Synchronize();

        _context.Input.PointerState = PdfPanelButtonState.Default;
        _context.Synchronize();
    }

    private float ToPanelDistance(float distance) => distance * _context.ReferenceScale / PdfPanelContext.DefaultReferenceScale;

    private static bool HasSameFingers(PdfPanelTouchPoint[] previousTouches, PdfPanelTouchPoint[] touches)
    {
        if (previousTouches.Length != touches.Length)
        {
            return false;
        }

        foreach (PdfPanelTouchPoint touch in touches)
        {
            if (!Array.Exists(previousTouches, previousTouch => previousTouch.Id == touch.Id))
            {
                return false;
            }
        }

        return true;
    }

    private static PdfPoint GetCenter(PdfPanelTouchPoint[] touches)
    {
        float sumX = 0;
        float sumY = 0;

        foreach (PdfPanelTouchPoint touch in touches)
        {
            sumX += touch.Position.X;
            sumY += touch.Position.Y;
        }

        return new PdfPoint(sumX / touches.Length, sumY / touches.Length);
    }

    /// <summary>
    /// Returns the average distance of the fingers from <paramref name="center"/>, zero for a single finger.
    /// </summary>
    private static float GetSpread(PdfPanelTouchPoint[] touches, in PdfPoint center)
    {
        if (touches.Length == 1)
        {
            return 0;
        }

        float sum = 0;

        foreach (PdfPanelTouchPoint touch in touches)
        {
            sum += PdfPoint.Distance(touch.Position, center);
        }

        return sum / touches.Length;
    }
}
