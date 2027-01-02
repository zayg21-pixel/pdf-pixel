using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Input;

/// <summary>
/// Turns pointer, wheel, key and text input into pointer, click, drag, scroll, key and text events.
/// </summary>
public sealed class PdfPanelInput
{
    private PdfPanelPointerPosition? _pressPosition;
    private PdfPanelPointerPosition? _lastPosition;
    private int _clickCount = 1;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelInput"/>.
    /// </summary>
    internal PdfPanelInput()
    {
    }

    /// <summary>
    /// Occurs when the pointer button is pressed.
    /// </summary>
    public event EventHandler<PdfPanelPointerEventArgs>? PointerPressed;

    /// <summary>
    /// Occurs when the pointer moves while no drag is in progress.
    /// </summary>
    public event EventHandler<PdfPanelPointerEventArgs>? PointerMoved;

    /// <summary>
    /// Occurs when the pointer button is released.
    /// </summary>
    public event EventHandler<PdfPanelPointerEventArgs>? PointerReleased;

    /// <summary>
    /// Occurs when the pointer is released without having travelled
    /// <see cref="MinimumDragDistance"/> from the press position.
    /// </summary>
    public event EventHandler<PdfPanelPointerEventArgs>? PointerClicked;

    /// <summary>
    /// Occurs when the pointer travels <see cref="MinimumDragDistance"/> while pressed.
    /// </summary>
    public event EventHandler<PdfPanelDragEventArgs>? DragStarted;

    /// <summary>
    /// Occurs when the pointer moves while a drag is in progress.
    /// </summary>
    public event EventHandler<PdfPanelDragEventArgs>? DragMoved;

    /// <summary>
    /// Occurs when a drag in progress ends.
    /// </summary>
    public event EventHandler<PdfPanelDragEventArgs>? DragEnded;

    /// <summary>
    /// Occurs when the pointer leaves the panel.
    /// </summary>
    public event EventHandler? PointerExited;

    /// <summary>
    /// Occurs when a key is pressed.
    /// </summary>
    public event EventHandler<PdfPanelKeyEventArgs>? KeyPressed;

    /// <summary>
    /// Occurs when text is entered.
    /// </summary>
    public event EventHandler<PdfPanelTextEventArgs>? TextEntered;

    /// <summary>
    /// Occurs when the mouse wheel is turned.
    /// </summary>
    public event EventHandler<PdfPanelScrollEventArgs>? Scrolled;

    /// <summary>
    /// Current pointer position in panel coordinates, or null if pointer is not over the panel.
    /// </summary>
    public PdfPoint? PointerPosition { get; set; }

    /// <summary>
    /// Current pointer button state.
    /// </summary>
    public PdfPanelButtonState PointerState { get; set; }

    /// <summary>
    /// Number of clicks in quick succession the last press is part of, as the system counts them: 2 for a double-click. A host
    /// that does not report it leaves it at 1.
    /// </summary>
    public int PointerClickCount { get; set; } = 1;

    /// <summary>
    /// Modifier keys held at the current pointer state.
    /// </summary>
    public PdfPanelKeyModifiers PointerModifiers { get; set; }

    /// <summary>
    /// Whether keys and text go to the panel. The caret is hidden while they do not. A host that does not report the
    /// keyboard focus leaves it set.
    /// </summary>
    public bool HasKeyboardFocus { get; set; } = true;

    /// <summary>
    /// Distance the pointer travels from the press position before a press becomes a drag, in panel pixels.
    /// </summary>
    public float MinimumDragDistance { get; set; } = 4f;

    /// <summary>
    /// Cursor shape the last pointer event resolved to.
    /// </summary>
    public PdfPanelCursor Cursor { get; private set; }

    /// <summary>
    /// Whether a drag is in progress.
    /// </summary>
    public bool IsDragging { get; private set; }

    /// <summary>
    /// Pointer button state of the last report.
    /// </summary>
    internal PdfPanelButtonState ButtonState { get; private set; }

    /// <summary>
    /// Reports a key press with the modifiers held at the time, and returns whether the panel handled it. The host keeps
    /// its own use of a key the panel did not handle, and renders the panel again after one it did.
    /// </summary>
    public bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        PdfPanelKeyEventArgs args = new(key, modifiers);
        KeyPressed?.Invoke(this, args);

        return args.IsHandled;
    }

    /// <summary>
    /// Reports text entered with the keyboard or another input method, without control characters, and returns whether
    /// the panel handled it. The host renders the panel again after text it did. A key that enters text is reported with
    /// <see cref="PressKey"/> first, and its text only when the panel did not handle the key.
    /// </summary>
    public bool EnterText(string text)
    {
        PdfPanelTextEventArgs args = new(text);
        TextEntered?.Invoke(this, args);

        return args.IsHandled;
    }

    /// <summary>
    /// Reports a turn of the mouse wheel by <paramref name="horizontalDistance"/> and <paramref name="verticalDistance"/>,
    /// in panel pixels, positive to the right and down. The host renders the panel again after it.
    /// </summary>
    public void Scroll(float horizontalDistance, float verticalDistance)
    {
        PdfPanelScrollEventArgs args = new(horizontalDistance, verticalDistance);
        Scrolled?.Invoke(this, args);
    }

    /// <summary>
    /// Reports <paramref name="position"/> with <see cref="PointerState"/>, raising the events
    /// for the transition from the previous report. A <see langword="null"/> position reports the pointer leaving the panel.
    /// </summary>
    internal void Synchronize(PdfPanelPointerPosition? position)
    {
        if (position == null)
        {
            Leave();
            return;
        }

        Update(position.Value, PointerState);
    }

    /// <summary>
    /// Reports the pointer leaving the panel, cancelling a press or drag in progress.
    /// </summary>
    internal void Leave()
    {
        if (_lastPosition == null)
        {
            return;
        }

        Cancel();

        _lastPosition = null;
        Cursor = PdfPanelCursor.Arrow;

        PointerExited?.Invoke(this, EventArgs.Empty);
    }

    private void Update(in PdfPanelPointerPosition position, PdfPanelButtonState buttonState)
    {
        PdfPanelButtonState previousState = ButtonState;
        ButtonState = buttonState;

        if (buttonState == PdfPanelButtonState.Pressed && previousState == PdfPanelButtonState.Default)
        {
            Press(position);
            return;
        }

        if (buttonState == PdfPanelButtonState.Default && previousState == PdfPanelButtonState.Pressed)
        {
            Release(position);
            return;
        }

        if (_lastPosition == null || _lastPosition.Value != position)
        {
            Move(position);
        }
    }

    private void Cancel()
    {
        PdfPanelPointerPosition? pressPosition = _pressPosition;
        bool wasDragging = IsDragging;

        _pressPosition = null;
        IsDragging = false;
        ButtonState = PdfPanelButtonState.Default;

        if (!wasDragging || pressPosition == null || _lastPosition == null)
        {
            return;
        }

        PdfPanelDragEventArgs dragArgs = new(pressPosition.Value, _lastPosition.Value, _clickCount);
        DragEnded?.Invoke(this, dragArgs);
    }

    private void Press(in PdfPanelPointerPosition position)
    {
        _pressPosition = position;
        _lastPosition = position;
        _clickCount = PointerClickCount;
        IsDragging = false;

        PdfPanelPointerEventArgs args = new(position, _clickCount);
        PointerPressed?.Invoke(this, args);
    }

    private void Move(in PdfPanelPointerPosition position)
    {
        _lastPosition = position;

        if (_pressPosition != null)
        {
            PdfPanelPointerPosition pressPosition = _pressPosition.Value;

            if (!IsDragging && HasTravelledDragDistance(pressPosition, position))
            {
                IsDragging = true;

                PdfPanelDragEventArgs startArgs = new(pressPosition, position, _clickCount);
                DragStarted?.Invoke(this, startArgs);
                Cursor = startArgs.Cursor;
                return;
            }

            if (IsDragging)
            {
                PdfPanelDragEventArgs moveArgs = new(pressPosition, position, _clickCount);
                DragMoved?.Invoke(this, moveArgs);
                Cursor = moveArgs.Cursor;
                return;
            }
        }

        PdfPanelPointerEventArgs args = new(position, _clickCount);
        PointerMoved?.Invoke(this, args);
        Cursor = args.Cursor;
    }

    private void Release(in PdfPanelPointerPosition position)
    {
        PdfPanelPointerPosition? pressPosition = _pressPosition;
        bool wasDragging = IsDragging;

        _pressPosition = null;
        _lastPosition = position;
        IsDragging = false;

        PdfPanelPointerEventArgs releasedArgs = new(position, _clickCount);
        PointerReleased?.Invoke(this, releasedArgs);

        if (pressPosition == null)
        {
            return;
        }

        if (wasDragging)
        {
            PdfPanelDragEventArgs dragArgs = new(pressPosition.Value, position, _clickCount);
            DragEnded?.Invoke(this, dragArgs);
            return;
        }

        PdfPanelPointerEventArgs clickArgs = new(pressPosition.Value, _clickCount);
        PointerClicked?.Invoke(this, clickArgs);
    }

    private bool HasTravelledDragDistance(in PdfPanelPointerPosition pressPosition, in PdfPanelPointerPosition position)
        => PdfPoint.Distance(pressPosition.PanelPosition, position.PanelPosition) >= MinimumDragDistance;
}
