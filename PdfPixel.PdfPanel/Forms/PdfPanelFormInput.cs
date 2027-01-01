using PdfPixel.Annotations;
using PdfPixel.Forms;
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
    /// handles.
    /// </summary>
    public PdfPanelFormInput(PdfPanelContext context, PdfPanelInput input, PdfPanelAnnotations annotations, PdfPanelForms forms)
    {
        _context = context;
        _input = input;
        _annotations = annotations;
        _forms = forms;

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
            _forms.Editor?.Click(args.Position, _input.PointerModifiers);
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
        if (!args.IsHandled && _forms.Editor != null)
        {
            args.IsHandled = _forms.Editor.EnterText(args.Text);
        }
    }

    private void OnScrolled(object? sender, PdfPanelScrollEventArgs args)
    {
        if (args.IsHandled || _forms.Editor == null || _input.PointerPosition == null)
        {
            return;
        }

        PdfPanelPointerPosition position = _context.ResolvePointerPosition(_input.PointerPosition.Value);

        if (_forms.Editor.CanScrollAt(position))
        {
            args.IsHandled = true;
            _forms.Editor.Scroll(args.VerticalDistance, position);
        }
    }

    private void OnDragStarted(object? sender, PdfPanelDragEventArgs args)
    {
        if (args.IsHandled)
        {
            return;
        }

        if (_forms.Editor?.Contains(args.StartPosition) != true)
        {
            MoveFocusToDrag(args.StartPosition);
        }

        if (_forms.Editor?.Contains(args.StartPosition) == true)
        {
            args.IsHandled = true;
            _draggedEditor = _forms.Editor;
            _forms.Editor.StartDrag(args, _input.PointerModifiers);
        }
    }

    /// <summary>
    /// Focuses the text field at <paramref name="startPosition"/> of a drag, which selects text in it. A drag that starts
    /// elsewhere ends editing, as a click there does.
    /// </summary>
    private void MoveFocusToDrag(in PdfPanelPointerPosition startPosition)
    {
        PdfAnnotationPopup? widget = _annotations.HitTest(startPosition);

        if (widget != null && widget.CanFocus() && widget.PageAnnotation.Content.IsEditableTextWidget())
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
        if (_draggedEditor != null && _draggedEditor == _forms.Editor)
        {
            _draggedEditor.Drag(args);
        }
    }

    private void OnDragEnded(object? sender, PdfPanelDragEventArgs args)
    {
        OnDragMoved(sender, args);
        _draggedEditor = null;
    }

    private void OnPanStarted(object? sender, PdfPanelPanEventArgs args)
    {
        bool scrollsEditor = !args.IsHandled && _forms.Editor?.CanScrollAt(args.Position) == true;
        _pannedEditor = scrollsEditor ? _forms.Editor : null;
    }

    private void OnPanMoved(object? sender, PdfPanelPanEventArgs args)
    {
        if (!args.IsHandled && _pannedEditor != null && _pannedEditor == _forms.Editor)
        {
            args.IsHandled = true;
            _pannedEditor.Scroll(-args.Translation.Y, pointerPosition: null);
        }
    }

    private void OnPanEnded(object? sender, PdfPanelPanEventArgs args)
    {
        args.IsHandled |= _pannedEditor != null && _pannedEditor == _forms.Editor;
        _pannedEditor = null;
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
