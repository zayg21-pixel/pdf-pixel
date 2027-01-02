using PdfPixel.Annotations;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Passes the input of the user to the form fields: clicks and keys that move the focus or activate a widget, and
/// everything the open editor uses.
/// </summary>
internal sealed class PdfPanelFormInput
{
    private readonly PdfPanelContext _context;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelAnnotations _annotations;
    private readonly PdfPanelForms _forms;
    private PdfPanelFieldEditor? _draggedEditor;
    private PdfPanelFieldEditor? _pannedEditor;

    /// <summary>
    /// Subscribes <paramref name="forms"/> to the given input, after <paramref name="annotations"/>, whose clicks it
    /// handles and whose cursor it replaces.
    /// </summary>
    public PdfPanelFormInput(PdfPanelContext context, PdfPanelInput input, PdfPanelAnnotations annotations, PdfPanelForms forms)
    {
        _context = context;
        _input = input;
        _annotations = annotations;
        _forms = forms;

        _input.PointerMoved += OnPointerMoved;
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
    /// Unsubscribes from the input.
    /// </summary>
    public void Dispose()
    {
        _input.PointerMoved -= OnPointerMoved;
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
    }

    private void OnPointerMoved(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfPoint? point = GetPointInEditor(args.Position);

        if ((point != null && _forms.Editor?.HasArrowCursor(point.Value) == true) || IsOverComboBoxArrow(args.Position))
        {
            args.Cursor = PdfPanelCursor.Arrow;
        }
    }

    /// <summary>
    /// Returns whether <paramref name="position"/> is over the arrow of an editable combo box, which does not have the cursor
    /// of its text. The combo box needs no focus.
    /// </summary>
    private bool IsOverComboBoxArrow(in PdfPanelPointerPosition position)
    {
        PdfAnnotationPopup? widget = _annotations.ActiveAnnotation;

        if (widget?.PageAnnotation.Content is not PdfWidgetAnnotation { Field: PdfChoiceFormField { AllowsText: true } } annotation)
        {
            return false;
        }

        PdfPoint? point = new PdfPanelFieldSpace(_context, widget).GetPoint(position);
        PdfFieldBox box = new(annotation, annotation.UprightRectangle);

        return point?.X >= PdfFieldComboBoxContent.GetArrowBox(box.ContentBox).Left;
    }

    private void OnPointerClicked(object? sender, PdfPanelPointerEventArgs args)
    {
        PdfAnnotationPopup? widget = _annotations.ClickedAnnotation;

        if (widget == null && args.IsHandled)
        {
            return;
        }

        if (widget != null && widget.CanFocus())
        {
            _forms.Focus(widget);
            PdfPoint? point = _forms.Editor?.Space.GetPoint(args.Position);

            if (point != null)
            {
                _forms.Editor?.Click(point.Value, _input.PointerModifiers, args.ClickCount);
            }
        }
        else
        {
            _forms.ClearFocus();
        }

        if (widget?.PageAnnotation.Content is PdfWidgetAnnotation)
        {
            _forms.Activate(widget);
        }
    }

    private void OnKeyPressed(object? sender, PdfPanelKeyEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        if (_forms.Editor?.PressKey(args.Key, args.Modifiers) == true)
        {
            args.IsHandled = true;
            return;
        }

        switch (args.Key)
        {
            case PdfPanelKey.Tab when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = _forms.FocusNext();
                break;
            }
            case PdfPanelKey.Tab when args.Modifiers == PdfPanelKeyModifiers.Shift:
            {
                args.IsHandled = _forms.FocusPrevious();
                break;
            }
            case PdfPanelKey.Space when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = ActivateFocused();
                break;
            }
            case PdfPanelKey.Escape when args.Modifiers == PdfPanelKeyModifiers.None:
            {
                args.IsHandled = _forms.FocusedWidget != null;
                _forms.DiscardFocus();
                break;
            }
        }
    }

    private void OnTextEntered(object? sender, PdfPanelTextEventArgs args)
    {
        if (!args.IsHandled && _forms.Editor?.TextControl != null)
        {
            _forms.Editor.TextControl.EnterText(args.Text);
            args.IsHandled = true;
        }
    }

    private void OnScrolled(object? sender, PdfPanelScrollEventArgs args)
    {
        if (args.IsHandled || _forms.Editor == null || _input.PointerPosition == null)
        {
            return;
        }

        PdfPanelPointerPosition position = _context.ResolvePointerPosition(_input.PointerPosition.Value);

        PdfPoint? point = GetPointInEditor(position);

        if (point != null && _forms.Editor.CanScrollAt(point.Value))
        {
            args.IsHandled = true;
            _forms.Editor.Scroll(_forms.Editor.Space.GetDistance(args.VerticalDistance), point);
        }
    }

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        if (GetPointInEditor(args.StartPosition) == null)
        {
            MoveFocusToDrag(args.StartPosition);
        }

        PdfPoint? startPoint = GetPointInEditor(args.StartPosition);

        if (_forms.Editor != null && startPoint != null)
        {
            args.IsHandled = true;
            _draggedEditor = _forms.Editor;
            _forms.Editor.StartDrag(startPoint.Value, _input.PointerModifiers, args.ClickCount);
            OnDragMoved(sender, args);
        }
    }

    /// <summary>
    /// Focuses the form field at <paramref name="startPosition"/> of a drag, as a click does. A drag that starts elsewhere
    /// ends editing.
    /// </summary>
    private void MoveFocusToDrag(in PdfPanelPointerPosition startPosition)
    {
        PdfAnnotationPopup? widget = _annotations.HitTest(startPosition);

        if (widget != null && widget.CanFocus())
        {
            _forms.Focus(widget);
        }
        else if (_forms.Editor != null)
        {
            _forms.ClearFocus();
        }
    }

    private void OnDragMoved(object? sender, PdfPanelDragEventArgs args)
    {
        if (_draggedEditor == null || _draggedEditor != _forms.Editor)
        {
            return;
        }

        PdfPoint? point = _draggedEditor.Space.GetPoint(args.Position);

        if (point != null)
        {
            _draggedEditor.Drag(point.Value);
        }

        args.Cursor = _draggedEditor.DragCursor;
    }

    private void OnDragEnded(object? sender, PdfPanelDragEventArgs args)
    {
        OnDragMoved(sender, args);
        _draggedEditor = null;
    }

    private void OnPanStarted(object? sender, PdfPanelPanEventArgs args)
    {
        PdfPoint? point = GetPointInEditor(args.Position);
        bool scrollsEditor = !args.IsHandled && point != null && _forms.Editor?.CanScrollAt(point.Value) == true;
        _pannedEditor = scrollsEditor ? _forms.Editor : null;
    }

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (!args.IsHandled && _pannedEditor != null && _pannedEditor == _forms.Editor)
        {
            args.IsHandled = true;
            _pannedEditor.Scroll(_pannedEditor.Space.GetDistance(-args.Translation.Y), pointerPoint: null);
        }
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        args.IsHandled |= _pannedEditor != null && _pannedEditor == _forms.Editor;
        _pannedEditor = null;
    }

    /// <summary>
    /// Returns <paramref name="position"/> in the space of the open editor, or <see langword="null"/> when it is over neither
    /// the widget nor what the editor draws outside of it.
    /// </summary>
    private PdfPoint? GetPointInEditor(in PdfPanelPointerPosition position)
    {
        PdfPanelFieldEditor? editor = _forms.Editor;
        PdfPoint? point = editor?.Space.GetPoint(position);

        if (editor == null || point == null)
        {
            return null;
        }

        bool isOverEditor = editor.OuterBounds?.Contains(point.Value) == true || _annotations.IsOverContent(editor.Space.Widget, position);

        return isOverEditor ? point : null;
    }

    /// <summary>
    /// Activates the focused widget, and returns whether it did; a field the user types into or selects from keeps the key
    /// for that.
    /// </summary>
    private bool ActivateFocused()
    {
        if (_forms.FocusedWidget == null
            || _forms.FocusedWidget.PageAnnotation.Content is PdfWidgetAnnotation { Field: PdfTextFormField or PdfChoiceFormField })
        {
            return false;
        }

        _forms.Activate(_forms.FocusedWidget);

        return true;
    }
}
