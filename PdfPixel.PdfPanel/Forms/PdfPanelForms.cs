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
    private PdfPanelListBox? _listBox;
    private PdfPanelComboBox? _comboBox;
    private IReadOnlyList<int>? _originalSelectedIndices;
    private int _originalTopIndex;
    private bool _isPanningListBox;
    private bool _isEditorChanged;
    private PdfAnnotationPopup? _drawnWidget;
    private PdfRectangle _drawnFrame;
    private float _drawnUnit;
    private PdfAnnotationVisualStateKind _drawnVisualState;
    private int? _drawnPressedIndex;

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
        _input.KeyPressed += OnKeyPressed;
        _input.Scrolled += OnScrolled;
        _context.Touch.PanStarted += OnPanStarted;
        _context.Touch.PanMoved += OnPanMoved;
        _context.Touch.PanEnded += OnPanEnded;
        _dropDown.OptionClicked += OnOptionClicked;
    }

    /// <summary>
    /// Widget of the focused form field, or <see langword="null"/> when none is focused. A list box gets the options the
    /// user selects in it when it loses the focus, a combo box when one is chosen in its list.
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
        if (_listBox != null
            && GetChoiceField(FocusedWidget) is PdfChoiceFormField field
            && (field.SelectedIndices != _originalSelectedIndices || field.TopIndex != _originalTopIndex))
        {
            OpenEditor();
        }

        _isEditorChanged = true;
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

        _dropDown.Synchronize();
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

        CloseEditor();
        _context.Caret.Hide();
        FocusedWidget = widget;
        OpenEditor();
    }

    private static PdfChoiceFormField? GetChoiceField(PdfAnnotationPopup? widget)
        => (widget?.PageAnnotation.Content is PdfWidgetAnnotation { Field: PdfChoiceFormField field }) ? field : null;

    /// <summary>
    /// Starts editing the focused widget from the values of its field, if it is a list box or a combo box.
    /// </summary>
    private void OpenEditor()
    {
        _listBox = null;
        _comboBox = null;
        _isPanningListBox = false;

        if (FocusedWidget?.PageAnnotation.Content is not PdfWidgetAnnotation widget || GetChoiceField(FocusedWidget) is not PdfChoiceFormField field)
        {
            return;
        }

        PdfFieldBox box = new(widget, widget.UprightRectangle);

        if (!box.ContentBox.HasArea)
        {
            return;
        }

        lock (_panelDocument.DocumentLocker)
        {
            PdfFieldTextStyle style = new(widget, RenderingParameters);

            if (field.IsListBox)
            {
                _listBox = new PdfPanelListBox(box, style, field.Options, field.AllowsSeveralOptions, field.SelectedIndices, field.TopIndex);
            }
            else
            {
                _comboBox = new PdfPanelComboBox(box, style, field);
            }
        }

        _originalSelectedIndices = field.SelectedIndices;
        _originalTopIndex = field.TopIndex;
        _isEditorChanged = true;
    }

    /// <summary>
    /// Ends editing the focused widget, and writes what the user changed in a list box to its field.
    /// </summary>
    private void CloseEditor()
    {
        PdfPanelListBox? listBox = _listBox;
        _listBox = null;
        _comboBox = null;
        _dropDown.Close();

        if (listBox == null || GetChoiceField(FocusedWidget) is not PdfChoiceFormField field)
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

    /// <summary>
    /// Opens the list of the focused combo box, and returns whether it did.
    /// </summary>
    private bool OpenDropDown() => FocusedWidget != null && _comboBox != null && _dropDown.Open(FocusedWidget, _comboBox);

    /// <summary>
    /// Writes the option selected in the list of the focused combo box to its field, closes the list and returns whether it
    /// was open.
    /// </summary>
    private bool ChooseOption()
    {
        PdfPanelListBox? listBox = _dropDown.ListBox;

        if (listBox == null || _comboBox == null)
        {
            return false;
        }

        PdfChoiceFormField field = _comboBox.Field;
        _dropDown.Close();

        if (listBox.SelectedIndices.Count > 0 && !listBox.SelectedIndices.SequenceEqual(field.SelectedIndices))
        {
            lock (_panelDocument.DocumentLocker)
            {
                field.Select(listBox.SelectedIndices);
            }

            _isEditorChanged = true;
            Redraw(field);
        }

        return true;
    }

    private void OnOptionClicked(object? sender, EventArgs args) => ChooseOption();

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfAnnotationPopup? widget = _annotations.ClickedAnnotation;

        if (widget == null && args.IsHandled)
        {
            return;
        }

        if (widget != null && CanFocus(widget))
        {
            // The rows of an appearance stream are not known, so the first click only replaces it with the list box.
            bool showsRows = widget == FocusedWidget || widget.PageAnnotation.Content is PdfWidgetAnnotation { UsesAppearanceStream: false };

            Focus(widget);

            if (showsRows)
            {
                ClickListBox(args.Position);
            }

            if (_dropDown.ListBox != null)
            {
                _dropDown.Close();
            }
            else
            {
                OpenDropDown();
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
                args.IsHandled = ChooseOption() || OpenDropDown() || ActivateFocused();
                break;
            }
            case PdfPanelKey.Enter when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = ChooseOption();
                break;
            }
            case PdfPanelKey.Up when args.Modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = MoveInList(step: -1, args.Modifiers);
                break;
            }
            case PdfPanelKey.Down when args.Modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = MoveInList(step: 1, args.Modifiers);
                break;
            }
            case PdfPanelKey.Escape when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = FocusedWidget != null;

                if (_dropDown.ListBox != null)
                {
                    _dropDown.Close();
                }
                else
                {
                    ClearFocus();
                }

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

        PdfPanelPointerPosition position = _context.ResolvePointerPosition(_input.PointerPosition.Value);

        if (IsOverScrollableList(position))
        {
            args.IsHandled = true;
            ScrollList(args.VerticalDistance);
            _dropDown.SelectAt(position);
        }
    }

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args) => args.IsHandled |= IsOverEditor(args.StartPosition);

    private void OnPanStarted(object? sender, PdfPanelPanEventArgs args) => _isPanningListBox = !args.IsHandled && IsOverScrollableList(args.Position);

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (!args.IsHandled && _isPanningListBox)
        {
            args.IsHandled = true;
            ScrollList(-args.Translation.Y);
        }
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        args.IsHandled |= _isPanningListBox;
        _isPanningListBox = false;
    }

    /// <summary>
    /// Returns the list the user selects in: the open one of the focused combo box, or the focused list box.
    /// </summary>
    private PdfPanelListBox? GetActiveList() => _dropDown.ListBox ?? _listBox;

    private bool IsOverScrollableList(in PdfPanelPointerPosition position)
    {
        if (GetActiveList()?.CanScroll != true)
        {
            return false;
        }

        return (_dropDown.ListBox != null) ? _dropDown.Contains(position) : IsOverFocusedWidget(position);
    }

    /// <summary>
    /// Returns whether <paramref name="position"/> is over the edited field or its open list.
    /// </summary>
    private bool IsOverEditor(in PdfPanelPointerPosition position)
    {
        if (_listBox == null && _comboBox == null)
        {
            return false;
        }

        return _dropDown.Contains(position) || IsOverFocusedWidget(position);
    }

    private bool IsOverFocusedWidget(in PdfPanelPointerPosition position)
    {
        PdfPoint? pdfPoint = GetPdfPoint(position);

        return pdfPoint != null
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
    /// Scrolls the list the user selects in by <paramref name="distance"/>, in panel pixels.
    /// </summary>
    private void ScrollList(float distance)
    {
        PdfPanelListBox? list = GetActiveList();

        if (list == null || FocusedWidget == null)
        {
            return;
        }

        PdfMatrix uprightToPage = FocusedWidget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
        list.ScrollBy(distance / (_context.Scale * uprightToPage.GetAxisLengths().Height));
        _isEditorChanged = true;
    }

    private void ClickListBox(in PdfPanelPointerPosition position)
    {
        PdfPoint? point = GetUprightPoint(position);

        if (_listBox == null || point == null)
        {
            return;
        }

        _listBox.Click(point.Value, _input.PointerModifiers);
        _isEditorChanged = true;
    }

    /// <summary>
    /// Returns <paramref name="position"/> in the space the focused widget is drawn upright in, or <see langword="null"/>
    /// when it is not on the page of the widget.
    /// </summary>
    private PdfPoint? GetUprightPoint(in PdfPanelPointerPosition position)
    {
        PdfPanelPagePoint? pagePoint = position.PagePoint;

        if (pagePoint == null || FocusedWidget == null || pagePoint.Value.PageNumber != FocusedWidget.PageAnnotation.Page.PageNumber)
        {
            return null;
        }

        return FocusedWidget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale).Invert().MapPoint(pagePoint.Value.Position);
    }

    /// <summary>
    /// Returns the index of the option the pointer is pressed on in the list the user selects in, or
    /// <see langword="null"/> when there is none.
    /// </summary>
    private int? GetPressedIndex()
    {
        PdfPanelListBox? list = GetActiveList();

        if (list == null || _input.PointerPosition == null || _input.ButtonState != PdfPanelButtonState.Pressed || _input.IsDragging)
        {
            return null;
        }

        PdfPoint? point = GetUprightPoint(_context.ResolvePointerPosition(_input.PointerPosition.Value));

        return (point != null) ? list.GetOptionAt(point.Value) : null;
    }

    /// <summary>
    /// Selects the next or previous option of the list the user selects in, or opens that of a focused combo box, and
    /// returns whether it did either.
    /// </summary>
    private bool MoveInList(int step, PdfPanelKeyModifiers modifiers)
    {
        PdfPanelListBox? list = GetActiveList();

        if (list == null)
        {
            return OpenDropDown();
        }

        list.Move(step, extendsSelection: modifiers == PdfPanelKeyModifiers.Shift);
        _isEditorChanged = true;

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
        var visualState = PdfAnnotationVisualStateKind.Normal;

        // One point at a zoom of 100%, which keeps the frame the same on screen at every zoom.
        float unit = _context.ReferenceScale / _context.Scale;

        if (widget != null)
        {
            frame = GetFrame(widget, unit);
        }

        if (_comboBox != null && widget?.PanelAnnotation.PointerState == PdfPanelPointerState.Pressed)
        {
            visualState = PdfAnnotationVisualStateKind.Down;
        }

        int? pressedIndex = GetPressedIndex();
        bool isEditorOutdated = _isEditorChanged || _dropDown.IsChanged;
        _isEditorChanged = false;
        _dropDown.IsChanged = false;

        // Together with the graphics, so that no tile is drawn with neither the annotation nor its editor.
        if (_drawnWidget != null)
        {
            _drawnWidget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Dynamic;
        }

        if (widget != null && (_listBox != null || _comboBox != null))
        {
            widget.PanelAnnotation.Kind = PdfPanelAnnotationKind.Editing;
        }

        if (widget == _drawnWidget
            && frame == _drawnFrame
            && unit == _drawnUnit
            && visualState == _drawnVisualState
            && pressedIndex == _drawnPressedIndex
            && !isEditorOutdated)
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
                CreateRecording(widget, frame, visualState, pressedIndex, unit),
                GetDrawnArea(widget, frame, unit));
        }

        _drawnWidget = widget;
        _drawnFrame = frame;
        _drawnUnit = unit;
        _drawnVisualState = visualState;
        _drawnPressedIndex = pressedIndex;
    }

    private PdfRectangle GetFrame(PdfAnnotationPopup widget, float unit)
    {
        PdfAnnotation annotation = widget.PageAnnotation.Content;
        PdfMatrix annotationToPage = widget.GetAnnotationToPageMatrix(_context.Scale, _context.ReferenceScale);

        return annotationToPage.MapRect(annotation.Rectangle).Inflate(FrameDistance * unit);
    }

    /// <summary>
    /// Returns the area of the page the frame, the editor and its open list are drawn in.
    /// </summary>
    private PdfRectangle GetDrawnArea(PdfAnnotationPopup widget, in PdfRectangle frame, float unit)
    {
        PdfRectangle area = frame;

        if (_dropDown.Bounds != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            area = PdfRectangle.Union(area, uprightToPage.MapRect(_dropDown.Bounds.Value));
        }

        return area.Inflate(DrawnAreaMargin * unit);
    }

    private PdfCommandRecorder CreateRecording(
        PdfAnnotationPopup widget,
        in PdfRectangle frame,
        PdfAnnotationVisualStateKind visualState,
        int? pressedIndex,
        float unit)
    {
        PdfCommandRecorder recorder = new();

        if (_listBox != null || _comboBox != null)
        {
            PdfMatrix uprightToPage = widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);
            float editorUnit = unit / uprightToPage.GetAxisLengths().Height;

            recorder.Process(SaveStateCommand.Instance);
            recorder.Process(new ConcatMatrixCommand(uprightToPage));

            lock (_panelDocument.DocumentLocker)
            {
                _listBox?.Draw(recorder, pressedIndex, editorUnit);
                _comboBox?.Draw(recorder, visualState, isOpen: _dropDown.ListBox != null);
                _dropDown.Draw(recorder, pressedIndex, editorUnit);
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
        _input.KeyPressed -= OnKeyPressed;
        _input.Scrolled -= OnScrolled;
        _context.Touch.PanStarted -= OnPanStarted;
        _context.Touch.PanMoved -= OnPanMoved;
        _context.Touch.PanEnded -= OnPanEnded;
        _dropDown.OptionClicked -= OnOptionClicked;
        _dropDown.Dispose();
    }
}
