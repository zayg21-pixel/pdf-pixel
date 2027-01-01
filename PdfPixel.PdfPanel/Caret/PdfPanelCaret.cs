using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.Transparency;
using System;
using System.Threading;

namespace PdfPixel.PdfPanel.Caret;

/// <summary>
/// The caret of the panel: a blinking line at the clicked place in the text, hidden while the panel has no keyboard focus.
/// It inverts the colors under it, so that it shows on text and on any background.
/// </summary>
public sealed class PdfPanelCaret : IDisposable
{
    internal static readonly TimeSpan DefaultBlinkInterval = TimeSpan.FromMilliseconds(500);

    private const float Thickness = 1f;

    // The pixels smoothing adds around the line.
    private const float DrawnAreaMargin = 1f;

    // White in difference mode, which inverts what is under it.
    private static readonly PdfPaint LinePaint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([1f, 1f, 1f]))
        .WithBlendMode(PdfBlendMode.Difference);

    private readonly PdfPanelContext _context;
    private readonly PdfPanelGraphics _graphics;
    private TimeSpan? _blinkInterval = DefaultBlinkInterval;
    private Timer? _blinkTimer;
    private int? _pageNumber;
    private PdfPoint _start;
    private PdfPoint _end;
    private bool _isLineShown;
    private bool _hasKeyboardFocus;
    private float _drawnUnit;

    /// <summary>
    /// Initializes a hidden <see cref="PdfPanelCaret"/> that draws into <paramref name="graphics"/>.
    /// </summary>
    internal PdfPanelCaret(PdfPanelContext context, PdfPanelGraphics graphics)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
    }

    /// <summary>
    /// Raised on the UI thread when blinking changed the graphics of the caret.
    /// </summary>
    internal event EventHandler? Blinked;

    /// <summary>
    /// Gets or sets how long the caret stays on and off while it blinks, or <see langword="null"/> when it does not blink.
    /// It never does in a document created without a synchronization context.
    /// </summary>
    public TimeSpan? BlinkInterval
    {
        get => _blinkInterval;

        set
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The interval must be positive.");
            }

            if (value != _blinkInterval)
            {
                _blinkInterval = value;
                Restart();
            }
        }
    }

    /// <summary>
    /// Shows the caret as a line between two points in page space, from now on for a whole blink interval.
    /// </summary>
    internal void Show(int pageNumber, in PdfPoint start, in PdfPoint end)
    {
        if (_pageNumber != pageNumber)
        {
            Hide();
        }

        _pageNumber = pageNumber;
        _start = start;
        _end = end;

        Restart();
    }

    /// <summary>
    /// Hides the caret.
    /// </summary>
    internal void Hide()
    {
        StopTimer();

        if (_pageNumber != null)
        {
            _graphics.SetRecording(_pageNumber.Value, PdfPanelGraphicsLayer.Caret, recording: null);
            _pageNumber = null;
        }
    }

    /// <summary>
    /// Shows or hides the line when the panel got or lost the keyboard focus, and keeps it equally thin on screen when the
    /// panel was zoomed.
    /// </summary>
    internal void Synchronize()
    {
        if (_context.Input.HasKeyboardFocus != _hasKeyboardFocus)
        {
            Restart();
        }

        if (_isLineShown && GetUnit() != _drawnUnit)
        {
            UpdateGraphics();
        }
    }

    private void Restart()
    {
        StopTimer();

        _hasKeyboardFocus = _context.Input.HasKeyboardFocus;

        if (_pageNumber == null)
        {
            return;
        }

        _isLineShown = _hasKeyboardFocus;
        UpdateGraphics();

        if (_hasKeyboardFocus && _blinkInterval != null && _context.Document.SynchronizationContext != null)
        {
            _blinkTimer = new Timer(OnBlinkDue);
            _blinkTimer.Change(_blinkInterval.Value, _blinkInterval.Value);
        }
    }

    private void StopTimer()
    {
        _blinkTimer?.Dispose();
        _blinkTimer = null;
    }

    private void OnBlinkDue(object? timer) => _context.Document.SynchronizationContext?.Post(Blink, timer);

    private void Blink(object? timer)
    {
        // A timer stopped after it was due.
        if (_blinkTimer == null || timer != _blinkTimer)
        {
            return;
        }

        _isLineShown = !_isLineShown;
        UpdateGraphics();
        Blinked?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateGraphics()
    {
        if (_pageNumber == null)
        {
            return;
        }

        if (!_isLineShown)
        {
            _graphics.SetRecording(_pageNumber.Value, PdfPanelGraphicsLayer.Caret, recording: null);
            return;
        }

        float unit = GetUnit();
        PdfRectangle? bounds = PdfRectangle.FromPoints([_start, _end]);

        if (bounds != null)
        {
            PdfRectangle area = bounds.Value.Inflate((Thickness + DrawnAreaMargin) * unit);
            _graphics.SetRecording(_pageNumber.Value, PdfPanelGraphicsLayer.Caret, CreateRecording(Thickness * unit), area);
        }

        _drawnUnit = unit;
    }

    /// <summary>
    /// Returns one point at a zoom of 100%, which keeps the line the same on screen at every zoom.
    /// </summary>
    private float GetUnit() => _context.ReferenceScale / _context.Scale;

    private PdfCommandRecorder CreateRecording(float thickness)
    {
        PdfCommandRecorder recorder = new();
        float lengthX = _end.X - _start.X;
        float lengthY = _end.Y - _start.Y;
        var length = (float)Math.Sqrt((lengthX * lengthX) + (lengthY * lengthY));

        if (length <= 0f)
        {
            return recorder;
        }

        float offsetX = -lengthY / length * thickness / 2f;
        float offsetY = lengthX / length * thickness / 2f;
        PdfPathBuilder line = new();
        line.MoveTo(_start.X + offsetX, _start.Y + offsetY);
        line.LineTo(_end.X + offsetX, _end.Y + offsetY);
        line.LineTo(_end.X - offsetX, _end.Y - offsetY);
        line.LineTo(_start.X - offsetX, _start.Y - offsetY);
        line.Close();
        recorder.Process(new DrawPathCommand(line.ToPath(), LinePaint));

        return recorder;
    }

    /// <inheritdoc />
    public void Dispose() => StopTimer();
}
