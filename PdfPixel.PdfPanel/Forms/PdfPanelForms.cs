using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Form fields of the panel: the focused field and the changes the user makes to the fields.
/// </summary>
public sealed class PdfPanelForms
{
    private const float FrameThickness = 1f;
    private const float FrameDistance = 2f;
    private const float FrameCornerRadius = 2f;
    private const float FrameDashLength = 3f;
    private const float FrameGapLength = 2f;
    private const float ScrollMargin = 10f;

    // Half of the line of the frame, and the pixels smoothing adds around it.
    private const float DrawnAreaMargin = 2f;

    private static readonly PdfColor FrameColor = new([26f / 255f, 115f / 255f, 232f / 255f]);
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelAnnotations _annotations;
    private readonly PdfPanelDropDown _dropDown;
    private readonly PdfPanelGraphics _graphics;
    private PdfPanelFieldEditor? _editor;
    private bool _isDraggingInEditor;
    private bool _isPanningEditor;
    private PdfAnnotationPopup? _drawnWidget;
    private PdfRectangle _drawnFrame;
    private float _drawnUnit;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelForms"/> drawing into <paramref name="graphics"/>, and subscribes it to the
    /// given input, after <paramref name="annotations"/>, whose clicks it handles. Combo boxes open
    /// <paramref name="dropDown"/>.
    /// </summary>
    internal PdfPanelForms(
        PdfPanelContext context,
        PdfPanelDocument panelDocument,
        PdfPanelInput input,
        PdfPanelAnnotations annotations,
        PdfPanelDropDown dropDown,
        PdfPanelGraphics graphics)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _annotations = annotations ?? throw new ArgumentNullException(nameof(annotations));
        _dropDown = dropDown ?? throw new ArgumentNullException(nameof(dropDown));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));

        _input.PointerClicked += OnPointerClicked;
        _input.DragStarted += OnDragStarted;
        _input.DragMoved += OnDragMoved;
        _input.DragEnded += OnDragEnded;
        _input.KeyPressed += OnKeyPressed;
        _input.TextEntered += OnTextEntered;
        _input.Scrolled += OnScrolled;
        _context.Touch.PanStarted += OnPanStarted;
        _context.Touch.PanMoved += OnPanMoved;
        _context.Touch.PanEnded += OnPanEnded;
    }

    /// <summary>
    /// Widget of the focused form field, or <see langword="null"/> when none is focused. A text field gets the text the
    /// user types, and a list box the options the user selects, when it or the panel loses the focus or
    /// <see cref="CommitEdit"/> is called; a text field on Enter too. Escape discards them. A combo box gets an option when
    /// it is chosen in its list.
    /// </summary>
    public PdfAnnotationPopup? FocusedWidget { get; private set; }

    /// <summary>
    /// Widget the user clicked, or activated with the keyboard, since the last <see cref="Synchronize"/>, or
    /// <see langword="null"/> when there is none.
    /// </summary>
    internal PdfAnnotationPopup? ActivatedWidget { get; private set; }

    /// <summary>
    /// Focuses <paramref name="widget"/> instead of the one focused before.
    /// </summary>
    /// <param name="widget">The widget of a form field the user can change.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="widget"/> is not one.</exception>
    public void Focus(PdfAnnotationPopup widget)
    {
        if (widget == null)
        {
            throw new ArgumentNullException(nameof(widget));
        }

        if (!CanFocus(widget))
        {
            throw new ArgumentException("The annotation is not the widget of a form field the user can change.", nameof(widget));
        }

        if (widget != FocusedWidget)
        {
            CommitEdit();
            SetFocusedWidget(widget);
        }
    }

    /// <summary>
    /// Focuses the next widget in tab order and scrolls it into view: the one after the focused widget, or the first one
    /// from the current page on when none is focused.
    /// </summary>
    /// <returns><see langword="false"/> when there is no further one, which leaves no widget focused.</returns>
    public bool FocusNext() => MoveFocus(isForward: true);

    /// <summary>
    /// Focuses the previous widget in tab order and scrolls it into view: the one before the focused widget, or the last
    /// one up to the current page when none is focused.
    /// </summary>
    /// <returns><see langword="false"/> when there is no further one, which leaves no widget focused.</returns>
    public bool FocusPrevious() => MoveFocus(isForward: false);

    /// <summary>
    /// Removes the focus from the focused form field.
    /// </summary>
    public void ClearFocus()
    {
        CommitEdit();
        SetFocusedWidget(null);
    }

    /// <summary>
    /// Writes what the user has changed in the focused text field or list box so far to the field, which keeps the focus.
    /// An application calls it before it reads or saves the values.
    /// </summary>
    public void CommitEdit() => _editor?.Commit();

    /// <summary>
    /// Shows the values of the form fields the application changed itself, from the next
    /// <see cref="PdfPanelContext.Render"/> on. Changes the user makes in the panel need no call.
    /// </summary>
    public void Redraw()
    {
        // The application's change replaces what the user changed in the same field so far.
        if (_editor?.IsFieldChanged == true)
        {
            OpenEditor();
        }

        if (_editor != null)
        {
            _editor.IsChanged = true;
        }

        Redraw(field: null);
    }

    /// <summary>
    /// Clears <see cref="ActivatedWidget"/>, removes the focus from a widget that can no longer have it, and updates the
    /// graphics of form editing.
    /// </summary>
    internal void Synchronize()
    {
        ActivatedWidget = null;

        if (FocusedWidget != null && !CanFocus(FocusedWidget))
        {
            ClearFocus();
        }

        if (!_input.HasKeyboardFocus)
        {
            CommitEdit();
        }

        _editor?.Synchronize();
        UpdateGraphics();
    }

    private static bool CanFocus(PdfAnnotationPopup widget)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;

        return annotation.IsEditableWidget()
            && annotation.IsVisible(isActive: true)
            && widget.IsInteractive;
    }

    /// <summary>
    /// Moves the focus to <paramref name="widget"/>, without what was not committed.
    /// </summary>
    private void SetFocusedWidget(PdfAnnotationPopup? widget)
    {
        if (widget == FocusedWidget)
        {
            return;
        }

        _context.Caret.Hide();
        FocusedWidget = widget;
        OpenEditor();
    }

    /// <summary>
    /// Opens the editor of the focused widget, if its field has one, in place of the open one.
    /// </summary>
    private void OpenEditor()
    {
        if (_editor != null)
        {
            _editor.Committed -= OnEditCommitted;
            _editor.Close();
        }

        _editor = (FocusedWidget != null) ? CreateEditor(FocusedWidget) : null;
        _isDraggingInEditor = false;
        _isPanningEditor = false;

        if (_editor != null)
        {
            _editor.Committed += OnEditCommitted;
        }
    }

    private PdfPanelFieldEditor? CreateEditor(PdfAnnotationPopup widget)
    {
        if (widget.PageAnnotation.Content is not PdfWidgetAnnotation { Field: PdfTextFormField or PdfChoiceFormField } annotation)
        {
            return null;
        }

        PdfFieldBox box = new(annotation, annotation.UprightRectangle);

        if (!box.ContentBox.HasArea)
        {
            return null;
        }

        // The text is laid out with the fonts of the document.
        lock (_panelDocument.DocumentLocker)
        {
            switch (annotation.Field)
            {
                case PdfTextFormField field when annotation.IsEditableTextWidget():
                {
                    return new PdfPanelTextBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters));
                }
                case PdfChoiceFormField { IsListBox: true } field:
                {
                    return new PdfPanelListBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters));
                }
                case PdfChoiceFormField field:
                {
                    return new PdfPanelComboBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters), _dropDown);
                }
                default:
                {
                    return null;
                }
            }
        }
    }

    private void OnEditCommitted(object? sender, EventArgs args)
    {
        if (FocusedWidget?.PageAnnotation.Content is PdfWidgetAnnotation { Field: not null } widget)
        {
            Redraw(widget.Field);
        }
    }

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfAnnotationPopup? widget = _annotations.ClickedAnnotation;

        if (widget == null && args.IsHandled)
        {
            return;
        }

        if (widget != null && CanFocus(widget))
        {
            Focus(widget);
            _editor?.Click(args.Position, _input.PointerModifiers);
        }
        else
        {
            ClearFocus();
        }

        if (widget?.PageAnnotation.Content is PdfWidgetAnnotation)
        {
            Activate(widget);
        }
    }

    private void OnKeyPressed(object? sender, PdfPanelKeyEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        if (_editor?.PressKey(args.Key, args.Modifiers) == true)
        {
            args.IsHandled = true;
            return;
        }

        switch (args.Key)
        {
            case PdfPanelKey.Tab when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = FocusNext();
                break;
            }
            case PdfPanelKey.Tab when args.Modifiers == PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = FocusPrevious();
                break;
            }
            case PdfPanelKey.Space when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = ActivateFocused();
                break;
            }
            case PdfPanelKey.Escape when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = FocusedWidget != null;
                SetFocusedWidget(null);
                break;
            }
        }
    }

    private void OnTextEntered(object? sender, PdfPanelTextEventArgs args)
    {
        if (!args.IsHandled && _editor != null)
        {
            args.IsHandled = _editor.EnterText(args.Text);
        }
    }

    private void OnScrolled(object? sender, PdfPanelScrollEventArgs args)
    {
        if (args.IsHandled || _editor == null || _input.PointerPosition == null)
        {
            return;
        }

        PdfPanelPointerPosition position = _context.ResolvePointerPosition(_input.PointerPosition.Value);

        if (_editor.CanScrollAt(position))
        {
            args.IsHandled = true;
            _editor.Scroll(args.VerticalDistance, position);
        }
    }

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        if (_editor?.Contains(args.StartPosition) != true)
        {
            MoveFocusToDrag(args.StartPosition);
        }

        if (_editor?.Contains(args.StartPosition) == true)
        {
            args.IsHandled = true;
            _isDraggingInEditor = true;
            _editor.StartDrag(args, _input.PointerModifiers);
        }
    }

    /// <summary>
    /// Focuses the text field at <paramref name="startPosition"/> of a drag, which selects text in it. A drag that starts
    /// elsewhere ends editing, as a click there does.
    /// </summary>
    private void MoveFocusToDrag(in PdfPanelPointerPosition startPosition)
    {
        PdfAnnotationPopup? widget = _annotations.HitTest(startPosition);

        if (widget != null && CanFocus(widget) && widget.PageAnnotation.Content.IsEditableTextWidget())
        {
            Focus(widget);
        }
        else if (_editor != null)
        {
            ClearFocus();
        }
    }

    private void OnDragMoved(object? sender, PdfPanelDragEventArgs args)
    {
        if (_isDraggingInEditor)
        {
            _editor?.Drag(args);
        }
    }

    private void OnDragEnded(object? sender, PdfPanelDragEventArgs args)
    {
        OnDragMoved(sender, args);
        _isDraggingInEditor = false;
    }

    private void OnPanStarted(object? sender, PdfPanelPanEventArgs args)
        => _isPanningEditor = !args.IsHandled && _editor?.CanScrollAt(args.Position) == true;

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (!args.IsHandled && _isPanningEditor)
        {
            args.IsHandled = true;
            _editor?.Scroll(-args.Translation.Y, pointerPosition: null);
        }
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        args.IsHandled |= _isPanningEditor;
        _isPanningEditor = false;
    }

    /// <summary>
    /// Activates the focused widget, and returns whether it did; a field the user types into or selects from keeps the key
    /// for that.
    /// </summary>
    private bool ActivateFocused()
    {
        if (FocusedWidget == null
            || FocusedWidget.PageAnnotation.Content is PdfWidgetAnnotation { Field: PdfTextFormField or PdfChoiceFormField })
        {
            return false;
        }

        Activate(FocusedWidget);

        return true;
    }

    private void Activate(PdfAnnotationPopup widget)
    {
        ActivatedWidget = widget;
        Toggle(widget);
    }

    private bool MoveFocus(bool isForward)
    {
        PdfAnnotationPopup? widget = FindWidget(isForward);

        if (widget == null)
        {
            ClearFocus();
            return false;
        }

        Focus(widget);
        _editor?.SelectText();

        float unit = _context.ReferenceScale / _context.Scale;
        PdfPanelPage page = _panelDocument.Pages[widget.PageAnnotation.Page.PageNumber - 1];
        _context.ScrollIntoView(page, GetFrame(widget, unit).Inflate(ScrollMargin * unit));

        return true;
    }

    /// <summary>
    /// Returns the widget that follows the focused one in tab order, or precedes it, and <see langword="null"/> when none
    /// does.
    /// </summary>
    private PdfAnnotationPopup? FindWidget(bool isForward)
    {
        if (_panelDocument.Document.InteractiveForm == null || _panelDocument.Pages.Count == 0)
        {
            return null;
        }

        int step = isForward ? 1 : -1;
        int startPageNumber = FocusedWidget?.PageAnnotation.Page.PageNumber ?? _context.GetCurrentPage();

        for (int pageIndex = startPageNumber - 1; pageIndex >= 0 && pageIndex < _panelDocument.Pages.Count; pageIndex += step)
        {
            List<PdfAnnotationPopup> widgets = GetWidgetsInTabOrder(_panelDocument.Pages[pageIndex]);
            int focusedIndex = -1;

            if (FocusedWidget != null)
            {
                focusedIndex = widgets.IndexOf(FocusedWidget);
            }

            if (focusedIndex < 0 && !isForward)
            {
                focusedIndex = widgets.Count;
            }

            for (int widgetIndex = focusedIndex + step; widgetIndex >= 0 && widgetIndex < widgets.Count; widgetIndex += step)
            {
                if (CanFocus(widgets[widgetIndex]))
                {
                    return widgets[widgetIndex];
                }
            }
        }

        return null;
    }

    private List<PdfAnnotationPopup> GetWidgetsInTabOrder(PdfPanelPage page)
    {
        // The worker loads only the pages it renders.
        if (page.Popups == null)
        {
            lock (_panelDocument.DocumentLocker)
            {
                page.CacheEntry.LoadAnnotations(page);
            }
        }

        return PdfPanelTabOrder.GetWidgets(page, page.Popups ?? Array.Empty<PdfAnnotationPopup>());
    }

    /// <summary>
    /// Switches the check box or radio button of <paramref name="widget"/>, if it is one.
    /// </summary>
    private void Toggle(PdfAnnotationPopup widget)
    {
        if (widget.PageAnnotation.Content is PdfWidgetAnnotation { Field: PdfToggleButtonFormField field } toggleWidget)
        {
            lock (_panelDocument.DocumentLocker)
            {
                field.Toggle(toggleWidget);
            }

            Redraw(field);
        }
    }

    /// <summary>
    /// Records the pages with a widget of <paramref name="field"/> again, or of any field when it is
    /// <see langword="null"/>, and starts a new version of these widgets.
    /// </summary>
    private void Redraw(PdfTerminalFormField? field)
    {
        foreach (PdfPanelPage page in _panelDocument.Pages)
        {
            List<PdfPanelAnnotation> widgets = GetWidgets(page, field);

            if (widgets.Count == 0)
            {
                continue;
            }

            RecordAnnotations(page);

            foreach (PdfPanelAnnotation widget in widgets)
            {
                widget.UpdateVersion();
            }
        }
    }

    /// <summary>
    /// Returns the loaded widgets of <paramref name="page"/> that belong to <paramref name="field"/>, or to any field when
    /// it is <see langword="null"/>.
    /// </summary>
    private static List<PdfPanelAnnotation> GetWidgets(PdfPanelPage page, PdfTerminalFormField? field)
    {
        List<PdfPanelAnnotation> widgets = [];
        IReadOnlyList<PdfPanelAnnotation>? pageAnnotations = page.CacheEntry.Annotations;

        if (pageAnnotations == null)
        {
            return widgets;
        }

        foreach (PdfPanelAnnotation panelAnnotation in pageAnnotations)
        {
            if (panelAnnotation.PageAnnotation.Content is PdfWidgetAnnotation { Field: not null } widget
                && (field == null || widget.Field == field))
            {
                widgets.Add(panelAnnotation);
            }
        }

        return widgets;
    }

    private void RecordAnnotations(PdfPanelPage page)
    {
        using PdfNonYieldingExecutionObserver observer = new();

        lock (_panelDocument.DocumentLocker)
        {
            PdfPageCacheEntryItem annotationContent = page.CacheEntry.AnnotationContent;

            // Without a recording, the worker records the page when it next needs it.
            if (annotationContent.ContentCommandRecording.HasContent)
            {
                PdfCommandRecorder? recording = _panelDocument.Document.GetAnnotationRecording(page.PageNumber, RenderingParameters, observer);
                annotationContent.UpdateContentCommandRecording(recording);
            }
        }
    }

    private void UpdateGraphics()
    {
        PdfAnnotationPopup? widget = FocusedWidget;
        PdfRectangle frame = PdfRectangle.Empty;

        // One point at a zoom of 100%, which keeps the frame the same on screen at every zoom.
        float unit = _context.ReferenceScale / _context.Scale;

        if (widget != null)
        {
            frame = GetFrame(widget, unit);
        }

        // Together with the graphics, so that no tile is drawn with neither the annotation nor its editor.
        if (_drawnWidget != null)
        {
            _drawnWidget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Dynamic;
        }

        if (widget != null && _editor != null)
        {
            widget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Editing;
        }

        if (widget == _drawnWidget
            && frame == _drawnFrame
            && unit == _drawnUnit
            && _editor?.IsChanged != true)
        {
            return;
        }

        if (_drawnWidget != null)
        {
            _graphics.SetRecording(_drawnWidget.PageAnnotation.Page.PageNumber, PdfPanelGraphicsLayer.Forms, null);
        }

        if (widget != null)
        {
            _graphics.SetRecording(
                widget.PageAnnotation.Page.PageNumber,
                PdfPanelGraphicsLayer.Forms,
                CreateRecording(widget, frame, unit),
                GetDrawnArea(widget, frame, unit));
        }

        _drawnWidget = widget;
        _drawnFrame = frame;
        _drawnUnit = unit;

        if (_editor != null)
        {
            _editor.IsChanged = false;
        }
    }

    private PdfRectangle GetFrame(PdfAnnotationPopup widget, float unit)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;
        PdfMatrix annotationToPage = widget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);

        return annotationToPage.MapRect(annotation.Rectangle).Inflate(FrameDistance * unit);
    }

    /// <summary>
    /// Returns the area of the page the frame and the editor are drawn in.
    /// </summary>
    private PdfRectangle GetDrawnArea(PdfAnnotationPopup widget, in PdfRectangle frame, float unit)
    {
        PdfRectangle area = frame;

        if (_editor?.OuterBounds != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            area = PdfRectangle.Union(area, uprightToPage.MapRect(_editor.OuterBounds.Value));
        }

        return area.Inflate(DrawnAreaMargin * unit);
    }

    private PdfCommandRecorder CreateRecording(PdfAnnotationPopup widget, in PdfRectangle frame, float unit)
    {
        PdfCommandRecorder recorder = new();

        if (_editor != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            float editorUnit = unit / uprightToPage.GetAxisLengths().Height;

            recorder.Process(SaveStateCommand.Instance);
            recorder.Process(new ConcatMatrixCommand(uprightToPage));

            lock (_panelDocument.DocumentLocker)
            {
                _editor.Draw(recorder, editorUnit);
            }

            recorder.Process(RestoreStateCommand.Instance);
        }

        PdfPathBuilder border = new();
        border.AddRoundRect(frame, FrameCornerRadius * unit, FrameCornerRadius * unit);

        var dashPattern = new float[] { FrameDashLength * unit, FrameGapLength * unit };
        PdfStrokeStyle strokeStyle = new(FrameThickness * unit, dashPattern: dashPattern);
        PdfPaint paint = new PdfPaint(strokeStyle)
            .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, FrameColor);

        recorder.Process(new DrawPathCommand(border.ToPath(), paint));

        return recorder;
    }

    /// <summary>
    /// Unsubscribes from the input.
    /// </summary>
    internal void Dispose()
    {
        _input.PointerClicked -= OnPointerClicked;
        _input.DragStarted -= OnDragStarted;
        _input.DragMoved -= OnDragMoved;
        _input.DragEnded -= OnDragEnded;
        _input.KeyPressed -= OnKeyPressed;
        _input.TextEntered -= OnTextEntered;
        _input.Scrolled -= OnScrolled;
        _context.Touch.PanStarted -= OnPanStarted;
        _context.Touch.PanMoved -= OnPanMoved;
        _context.Touch.PanEnded -= OnPanEnded;
        _dropDown.Dispose();
    }
}
