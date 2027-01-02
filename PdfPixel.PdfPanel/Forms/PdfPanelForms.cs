using PdfPixel.Annotations;
using PdfPixel.Forms;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Form fields of the panel: the focused field and the changes the user makes to the fields.
/// </summary>
public sealed class PdfPanelForms
{
    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelInput _input;
    private readonly PdfPanelDropDown _dropDown;
    private readonly PdfPanelFieldEditorFactory _editorFactory;
    private readonly PdfPanelFormGraphics _graphics;
    private readonly PdfPanelFormRecorder _recorder;
    private readonly PdfPanelFormInput _formInput;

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
        _dropDown = dropDown ?? throw new ArgumentNullException(nameof(dropDown));
        _editorFactory = new PdfPanelFieldEditorFactory(context, dropDown);
        _graphics = new PdfPanelFormGraphics(context, graphics);
        _recorder = new PdfPanelFormRecorder(panelDocument);
        _formInput = new PdfPanelFormInput(context, input, annotations, this);
    }

    /// <summary>
    /// Widget of the focused form field, or <see langword="null"/> when none is focused. A text field gets the text the
    /// user types, and a list box the options the user selects, when it or the panel loses the focus or
    /// <see cref="CommitEdit"/> is called; a text field on Enter too. Escape discards them. A combo box gets an option when
    /// it is chosen in its list.
    /// </summary>
    public PdfAnnotationPopup? FocusedWidget { get; private set; }

    /// <summary>
    /// Whether the focused field is one the user types text into.
    /// </summary>
    public bool IsEditingText => Editor?.TextControl != null;

    /// <summary>
    /// The text selected in the focused text field, which is empty when none is. It is always empty in a password field, whose
    /// text must not be copied.
    /// </summary>
    public string SelectedText => Editor?.TextControl?.SelectedText ?? string.Empty;

    /// <summary>
    /// Whether there is a change in the focused text field to undo.
    /// </summary>
    public bool CanUndo => Editor?.TextControl?.CanUndo == true;

    /// <summary>
    /// Whether there is an undone change in the focused text field to redo.
    /// </summary>
    public bool CanRedo => Editor?.TextControl?.CanRedo == true;

    /// <summary>
    /// Widget the user clicked, or activated with the keyboard, since the last <see cref="Synchronize"/>, or
    /// <see langword="null"/> when there is none.
    /// </summary>
    internal PdfAnnotationPopup? ActivatedWidget { get; private set; }

    /// <summary>
    /// Editor of the focused field, or <see langword="null"/> when no focused field has one.
    /// </summary>
    internal PdfPanelFieldEditor? Editor { get; private set; }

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

        if (!widget.CanFocus())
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
    public void CommitEdit() => Editor?.Commit();

    /// <summary>
    /// Removes <see cref="SelectedText"/> from the focused text field and returns it, for the clipboard.
    /// </summary>
    public string CutText()
    {
        string text = SelectedText;
        Editor?.TextControl?.RemoveSelectedText();

        return text;
    }

    /// <summary>
    /// Enters <paramref name="text"/> from the clipboard in the focused text field, in place of the selected text.
    /// </summary>
    /// <param name="text">The text, which a field of one line takes with spaces in place of line breaks.</param>
    public void PasteText(string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        Editor?.TextControl?.Paste(text);
    }

    /// <summary>
    /// Selects the whole text of the focused text field.
    /// </summary>
    public void SelectAllText() => Editor?.TextControl?.SelectAll();

    /// <summary>
    /// Takes back the last change the user made in the focused text field. The changes can be taken back until the field loses
    /// the focus.
    /// </summary>
    public void Undo() => Editor?.TextControl?.Undo();

    /// <summary>
    /// Makes the last change that <see cref="Undo"/> took back again.
    /// </summary>
    public void Redo() => Editor?.TextControl?.Redo();

    /// <summary>
    /// Shows the values of the form fields the application changed itself, from the next
    /// <see cref="PdfPanelContext.Render"/> on. Changes the user makes in the panel need no call.
    /// </summary>
    public void Redraw()
    {
        // The application's change replaces what the user changed in the same field so far.
        if (Editor?.IsFieldChanged == true)
        {
            OpenEditor();
        }

        if (Editor != null)
        {
            Editor.IsChanged = true;
        }

        _recorder.Redraw(field: null);
    }

    /// <summary>
    /// Clears <see cref="ActivatedWidget"/>, removes the focus from a widget that can no longer have it, and updates the
    /// graphics of form editing.
    /// </summary>
    internal void Synchronize()
    {
        ActivatedWidget = null;

        if (FocusedWidget != null && !FocusedWidget.CanFocus())
        {
            ClearFocus();
        }

        if (!_input.HasKeyboardFocus)
        {
            CommitEdit();
        }

        Editor?.Synchronize();
        _graphics.Update(FocusedWidget, Editor);
    }

    /// <summary>
    /// Removes the focus, without what was not committed.
    /// </summary>
    internal void DiscardFocus() => SetFocusedWidget(null);

    /// <summary>
    /// Makes <paramref name="widget"/> the <see cref="ActivatedWidget"/>, and switches it if it is a check box or radio
    /// button.
    /// </summary>
    internal void Activate(PdfAnnotationPopup widget)
    {
        ActivatedWidget = widget;
        Toggle(widget);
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
        if (Editor != null)
        {
            Editor.Committed -= OnEditCommitted;
            Editor.Close();
        }

        Editor = (FocusedWidget != null) ? _editorFactory.Create(FocusedWidget) : null;

        if (Editor != null)
        {
            Editor.Committed += OnEditCommitted;
        }
    }

    private void OnEditCommitted(object? sender, EventArgs args)
    {
        if (FocusedWidget?.PageAnnotation.Content is PdfWidgetAnnotation { Field: not null } widget)
        {
            _recorder.Redraw(widget.Field);
        }
    }

    private bool MoveFocus(bool isForward)
    {
        PdfAnnotationPopup? widget = PdfPanelTabOrder.FindWidget(_panelDocument, FocusedWidget, _context.GetCurrentPage(), isForward);

        if (widget == null)
        {
            ClearFocus();
            return false;
        }

        Focus(widget);

        // Several lines are left alone, as the next character would replace them.
        if (Editor?.TextControl?.IsMultiline == false)
        {
            Editor.TextControl.SelectAll();
        }

        _graphics.ScrollIntoView(widget);

        return true;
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

            _recorder.Redraw(field);
        }
    }

    /// <summary>
    /// Unsubscribes from the input.
    /// </summary>
    internal void Dispose()
    {
        _formInput.Dispose();
        _dropDown.Dispose();
    }
}
