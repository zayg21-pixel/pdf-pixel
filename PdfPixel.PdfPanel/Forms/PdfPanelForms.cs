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
using System.Linq;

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

    private static readonly PdfColor FrameColor = new([26f / 255f, 115f / 255f, 232f / 255f]);
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelAnnotations _annotations;
    private readonly PdfPanelGraphics _graphics;
    private PdfPanelListBox? _listBox;
    private IReadOnlyList<int>? _originalSelectedIndices;
    private int _originalTopIndex;
    private bool _isPanningListBox;
    private bool _isListBoxChanged;
    private PdfAnnotationPopup? _drawnWidget;
    private PdfRectangle _drawnFrame;
    private float _drawnUnit;

    /// <summary>
    /// Initializes a new <see cref="PdfPanelForms"/> drawing into <paramref name="graphics"/>, and subscribes it to the
    /// given input, after <paramref name="annotations"/>, whose clicks it handles.
    /// </summary>
    internal PdfPanelForms(
        PdfPanelContext context,
        PdfPanelDocument panelDocument,
        PdfPanelInput input,
        PdfPanelAnnotations annotations,
        PdfPanelGraphics graphics)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _annotations = annotations ?? throw new ArgumentNullException(nameof(annotations));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));

        _input.PointerClicked += OnPointerClicked;
        _input.KeyPressed += OnKeyPressed;
        _input.Scrolled += OnScrolled;
        _context.Touch.PanStarted += OnPanStarted;
        _context.Touch.PanMoved += OnPanMoved;
        _context.Touch.PanEnded += OnPanEnded;
    }

    /// <summary>
    /// Widget of the focused form field, or <see langword="null"/> when none is focused. A list box gets the options the
    /// user selects in it when it loses the focus.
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

        SetFocusedWidget(widget);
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
    public void ClearFocus() => SetFocusedWidget(null);

    /// <summary>
    /// Shows the values of the form fields the application changed itself, from the next
    /// <see cref="PdfPanelContext.Render"/> on. Changes the user makes in the panel need no call.
    /// </summary>
    public void Redraw()
    {
        // The application's change replaces what the user changed in the same list box so far.
        if (GetListBoxField(FocusedWidget) is PdfChoiceFormField field
            && (field.SelectedIndices != _originalSelectedIndices || field.TopIndex != _originalTopIndex))
        {
            OpenListBox();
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

        UpdateGraphics();
    }

    private static bool CanFocus(PdfAnnotationPopup widget)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;

        return annotation.IsEditableWidget()
            && annotation.IsVisible(isActive: true)
            && widget.IsInteractive;
    }

    private void SetFocusedWidget(PdfAnnotationPopup? widget)
    {
        if (widget == FocusedWidget)
        {
            return;
        }

        CloseListBox();
        FocusedWidget = widget;
        OpenListBox();
    }

    private static PdfChoiceFormField? GetListBoxField(PdfAnnotationPopup? widget)
        => (widget?.PageAnnotation.Content is PdfWidgetAnnotation { Field: PdfChoiceFormField { IsListBox: true } field }) ? field : null;

    /// <summary>
    /// Starts editing the focused widget from the values of its field, if it is a list box.
    /// </summary>
    private void OpenListBox()
    {
        _listBox = null;
        _isPanningListBox = false;

        if (FocusedWidget?.PageAnnotation.Content is not PdfWidgetAnnotation widget || GetListBoxField(FocusedWidget) is not PdfChoiceFormField field)
        {
            return;
        }

        PdfFieldBox box = new(widget);

        if (!box.ContentBox.HasArea)
        {
            return;
        }

        lock (_panelDocument.DocumentLocker)
        {
            PdfFieldTextStyle style = new(widget, RenderingParameters);
            _listBox = new PdfPanelListBox(box, style, field.Options, field.AllowsSeveralOptions, field.SelectedIndices, field.TopIndex);
        }

        _originalSelectedIndices = field.SelectedIndices;
        _originalTopIndex = field.TopIndex;
        _isListBoxChanged = true;
    }

    /// <summary>
    /// Ends editing the focused widget, if it is a list box, and writes what the user changed to its field.
    /// </summary>
    private void CloseListBox()
    {
        PdfPanelListBox? listBox = _listBox;
        _listBox = null;

        if (listBox == null || GetListBoxField(FocusedWidget) is not PdfChoiceFormField field)
        {
            return;
        }

        bool isSelectionChanged = _originalSelectedIndices != null && !listBox.SelectedIndices.SequenceEqual(_originalSelectedIndices);
        bool isScrolled = listBox.TopIndex != _originalTopIndex;

        if (!isSelectionChanged && !isScrolled)
        {
            return;
        }

        lock (_panelDocument.DocumentLocker)
        {
            if (isSelectionChanged)
            {
                field.Select(listBox.SelectedIndices);
            }

            if (isScrolled)
            {
                field.ScrollTo(listBox.TopIndex);
            }
        }

        Redraw(field);
    }

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfAnnotationPopup? widget = _annotations.ClickedAnnotation;

        if (widget != null && CanFocus(widget))
        {
            // The rows of an appearance stream are not known, so the first click only replaces it with the list box.
            bool showsRows = widget == FocusedWidget || widget.PageAnnotation.Content is PdfWidgetAnnotation { UsesAppearanceStream: false };

            Focus(widget);

            if (showsRows)
            {
                ClickListBox(args.Position);
            }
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
            case PdfPanelKey.Up when args.Modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = MoveInListBox(step: -1, args.Modifiers);
                break;
            }
            case PdfPanelKey.Down when args.Modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = MoveInListBox(step: 1, args.Modifiers);
                break;
            }
            case PdfPanelKey.Escape when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = FocusedWidget != null;
                ClearFocus();
                break;
            }
        }
    }

    private void OnScrolled(object? sender, PdfPanelScrollEventArgs args)
    {
        if (args.IsHandled || _input.PointerPosition == null)
        {
            return;
        }

        if (IsOverScrollableListBox(_context.ResolvePointerPosition(_input.PointerPosition.Value)))
        {
            args.IsHandled = true;
            ScrollListBox(args.VerticalDistance);
        }
    }

    private void OnPanStarted(object? sender, PdfPanelPanEventArgs args) => _isPanningListBox = !args.IsHandled && IsOverScrollableListBox(args.Position);

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (!args.IsHandled && _isPanningListBox)
        {
            args.IsHandled = true;
            ScrollListBox(-args.Translation.Y);
        }
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        args.IsHandled |= _isPanningListBox;
        _isPanningListBox = false;
    }

    private bool IsOverScrollableListBox(in PdfPanelPointerPosition position)
    {
        PdfPoint? pdfPoint = GetPdfPoint(position);

        return pdfPoint != null
            && _listBox?.CanScroll == true
            && FocusedWidget?.IsOverContent(pdfPoint.Value, _context.Scale, _context.ReferenceScale) == true;
    }

    /// <summary>
    /// Returns <paramref name="position"/> in PDF coordinates, or <see langword="null"/> when it is not on the page of the
    /// focused widget.
    /// </summary>
    private PdfPoint? GetPdfPoint(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null || pagePoint.Value.PageNumber != FocusedWidget?.PageAnnotation.Page.PageNumber)
        {
            return null;
        }

        return _panelDocument.Pages[pagePoint.Value.PageNumber - 1].PdfToPageMatrix.Invert().MapPoint(pagePoint.Value.Position);
    }

    /// <summary>
    /// Scrolls the focused list box by <paramref name="distance"/>, in panel pixels.
    /// </summary>
    private void ScrollListBox(float distance)
    {
        if (_listBox == null || FocusedWidget == null)
        {
            return;
        }

        PdfMatrix annotationToPage = FocusedWidget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);
        _listBox.ScrollBy(distance / (_context.Scale * annotationToPage.GetAxisLengths().Height));
        _isListBoxChanged = true;
    }

    private void ClickListBox(in PdfPanelPointerPosition position)
    {
        PdfPoint? pdfPoint = GetPdfPoint(position);

        if (_listBox == null || pdfPoint == null || FocusedWidget?.PageAnnotation.Content is not PdfWidgetAnnotation widget)
        {
            return;
        }

        PdfPoint point = FocusedWidget.ToAnnotationPoint(pdfPoint.Value, _context.Scale, _context.ReferenceScale);
        _listBox.Click(widget.UprightMatrix.Invert().MapPoint(point), _input.PointerModifiers);
        _isListBoxChanged = true;
    }

    /// <summary>
    /// Selects the next or previous option of the focused list box, and returns whether one is focused.
    /// </summary>
    private bool MoveInListBox(int step, PdfPanelKeyModifiers modifiers)
    {
        if (_listBox == null)
        {
            return false;
        }

        _listBox.Move(step, extendsSelection: modifiers == PdfPanelKeyModifiers.Shift);
        _isListBoxChanged = true;

        return true;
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

        bool isListBoxOutdated = _listBox != null && _isListBoxChanged;
        _isListBoxChanged = false;

        // Together with the graphics, so that no tile is drawn with neither the annotation nor its editor.
        if (_drawnWidget != null)
        {
            _drawnWidget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Dynamic;
        }

        if (widget != null && _listBox != null)
        {
            widget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Editing;
        }

        if (widget == _drawnWidget && frame == _drawnFrame && unit == _drawnUnit && !isListBoxOutdated)
        {
            return;
        }

        if (_drawnWidget != null)
        {
            _graphics.SetRecording(_drawnWidget.PageAnnotation.Page.PageNumber, PdfPanelGraphicsLayer.Forms, null);
        }

        if (widget != null)
        {
            _graphics.SetRecording(widget.PageAnnotation.Page.PageNumber, PdfPanelGraphicsLayer.Forms, CreateRecording(widget, frame, unit));
        }

        _drawnWidget = widget;
        _drawnFrame = frame;
        _drawnUnit = unit;
    }

    private PdfRectangle GetFrame(PdfAnnotationPopup widget, float unit)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;
        PdfMatrix annotationToPage = widget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);

        return annotationToPage.MapRect(annotation.Rectangle).Inflate(FrameDistance * unit);
    }

    private PdfCommandRecorder CreateRecording(PdfAnnotationPopup widget, in PdfRectangle frame, float unit)
    {
        PdfCommandRecorder recorder = new();

        if (_listBox != null && widget.PageAnnotation.Content is PdfWidgetAnnotation listBoxWidget)
        {
            PdfMatrix annotationToPage = widget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);

            recorder.Process(SaveStateCommand.Instance);
            recorder.Process(new ConcatMatrixCommand(annotationToPage));
            recorder.Process(new ConcatMatrixCommand(listBoxWidget.UprightMatrix));

            lock (_panelDocument.DocumentLocker)
            {
                _listBox.Draw(recorder, unit / annotationToPage.GetAxisLengths().Height);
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
        _input.KeyPressed -= OnKeyPressed;
        _input.Scrolled -= OnScrolled;
        _context.Touch.PanStarted -= OnPanStarted;
        _context.Touch.PanMoved -= OnPanMoved;
        _context.Touch.PanEnded -= OnPanEnded;
    }
}
