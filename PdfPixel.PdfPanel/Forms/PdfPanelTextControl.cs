using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Text;
using PdfPixel.Text;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the text of a text box with the input of the user, and shows the caret in it. Editors of form fields use it for
/// the part the user types into.
/// </summary>
internal sealed class PdfPanelTextControl
{
    private readonly PdfPanelContext _context;
    private readonly PdfPanelFieldSpace _space;
    private readonly PdfPanelTextBox _textBox;
    private string _originalText;
    private bool _isCaretOutdated = true;
    private bool _isDraggingScrollBar;
    private PdfPanelTextSelectionUnit _selectionUnit;
    private PdfRectangle? _shownCaret;

    /// <summary>
    /// Initializes the control of <paramref name="textBox"/>, which is in <paramref name="space"/>.
    /// </summary>
    public PdfPanelTextControl(PdfPanelContext context, PdfPanelFieldSpace space, PdfPanelTextBox textBox)
    {
        _context = context;
        _space = space;
        _textBox = textBox;
        _originalText = textBox.Text;
    }

    /// <summary>
    /// Whether the control changed since it was last drawn.
    /// </summary>
    public bool IsChanged { get; set; }

    /// <summary>
    /// Text as edited so far.
    /// </summary>
    public string Text => _textBox.Text;

    /// <summary>
    /// Whether <see cref="Text"/> differs from the one at the start or at the last <see cref="AcceptText"/>.
    /// </summary>
    public bool IsTextChanged => Text != _originalText;

    /// <summary>
    /// Whether the text can have several lines.
    /// </summary>
    public bool IsMultiline => _textBox.IsMultiline;

    /// <summary>
    /// The selected text that may be copied, or an empty one.
    /// </summary>
    public string SelectedText => _textBox.SelectedText;

    /// <summary>
    /// Whether there is a change to undo.
    /// </summary>
    public bool CanUndo => _textBox.CanUndo;

    /// <summary>
    /// Whether there is an undone change to redo.
    /// </summary>
    public bool CanRedo => _textBox.CanRedo;

    /// <summary>
    /// Whether the lines take more room than the box has.
    /// </summary>
    public bool CanScroll => _textBox.CanScroll;

    /// <summary>
    /// Cursor of the pointer during a drag that started over the control.
    /// </summary>
    public PdfPanelCursor DragCursor => _isDraggingScrollBar ? PdfPanelCursor.Arrow : PdfPanelCursor.IBeam;

    /// <summary>
    /// Shows the caret after input and when it is in another place, and hides it while text is selected or it is scrolled out
    /// of the box.
    /// </summary>
    public void Synchronize()
    {
        PdfRectangle? bounds = _textBox.GetCaretBounds();

        if (bounds == null)
        {
            _context.Caret.Hide();
            _shownCaret = null;
            return;
        }

        PdfMatrix spaceToPage = _space.ToPageMatrix;
        PdfPoint start = spaceToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Top));
        PdfPoint end = spaceToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Bottom));
        PdfRectangle caret = new(start.X, start.Y, end.X, end.Y);

        if (_isCaretOutdated || caret != _shownCaret)
        {
            _context.Caret.Show(_space.Widget.PageAnnotation.Page.PageNumber, start, end);
            _shownCaret = caret;
            _isCaretOutdated = false;
        }
    }

    /// <summary>
    /// Draws the box and the text.
    /// </summary>
    public void Draw(IPdfCommandProcessor processor) => _textBox.Draw(processor, _context.Text.SelectionPaint);

    /// <summary>
    /// Keeps <see cref="Text"/> as the one later changes are compared with.
    /// </summary>
    public void AcceptText() => _originalText = Text;

    /// <summary>
    /// Handles a key press, and returns whether the control uses the key.
    /// </summary>
    public bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        if ((modifiers & ~(PdfPanelKeyModifiers.Shift | PdfPanelKeyModifiers.Control)) != 0)
        {
            return false;
        }

        bool isShiftHeld = (modifiers & PdfPanelKeyModifiers.Shift) != 0;
        bool isControlHeld = (modifiers & PdfPanelKeyModifiers.Control) != 0;

        switch (key)
        {
            case PdfPanelKey.Left or PdfPanelKey.Right when isControlHeld:
            {
                _textBox.MoveWord(isForward: key == PdfPanelKey.Right, extendsSelection: isShiftHeld);
                break;
            }
            case PdfPanelKey.Home or PdfPanelKey.End when isControlHeld:
            {
                _textBox.MoveToTextEdge(isForward: key == PdfPanelKey.End, extendsSelection: isShiftHeld);
                break;
            }
            case var _ when isControlHeld:
            {
                return false;
            }
            case PdfPanelKey.Left or PdfPanelKey.Right:
            {
                _textBox.Move(isForward: key == PdfPanelKey.Right, extendsSelection: isShiftHeld);
                break;
            }
            case PdfPanelKey.Home or PdfPanelKey.End:
            {
                _textBox.MoveToLineEdge(isForward: key == PdfPanelKey.End, extendsSelection: isShiftHeld);
                break;
            }
            case PdfPanelKey.Up or PdfPanelKey.Down when _textBox.IsMultiline:
            {
                _textBox.MoveLine(isForward: key == PdfPanelKey.Down, extendsSelection: isShiftHeld);
                break;
            }
            case PdfPanelKey.Backspace:
            case PdfPanelKey.Delete when !isShiftHeld:
            {
                lock (_context.Document.DocumentLocker)
                {
                    _textBox.Delete(isForward: key == PdfPanelKey.Delete);
                }

                break;
            }
            case PdfPanelKey.Enter when _textBox.IsMultiline:
            {
                EnterText(PdfTextCharacters.LineBreak);
                break;
            }
            default:
            {
                return false;
            }
        }

        Update();

        return true;
    }

    /// <summary>
    /// Takes <paramref name="text"/> the user entered.
    /// </summary>
    public void EnterText(string text)
    {
        lock (_context.Document.DocumentLocker)
        {
            _textBox.EnterText(text);
        }

        Update();
    }

    /// <summary>
    /// Replaces the whole text with <paramref name="text"/>, as one change to undo.
    /// </summary>
    public void ReplaceText(string text)
    {
        SelectAll();

        if (text.Length > 0)
        {
            Paste(text);
        }
        else
        {
            RemoveSelectedText();
        }
    }

    /// <summary>
    /// Selects the whole text.
    /// </summary>
    public void SelectAll()
    {
        _textBox.SelectAll();
        Update();
    }

    /// <summary>
    /// Removes the selected text. Nothing happens in a password, whose text is not given to the clipboard.
    /// </summary>
    public void RemoveSelectedText()
    {
        if (_textBox.SelectedText.Length == 0)
        {
            return;
        }

        lock (_context.Document.DocumentLocker)
        {
            _textBox.Delete(isForward: false);
        }

        Update();
    }

    /// <summary>
    /// Takes <paramref name="text"/> from the clipboard.
    /// </summary>
    public void Paste(string text)
    {
        lock (_context.Document.DocumentLocker)
        {
            _textBox.Paste(text);
        }

        Update();
    }

    /// <summary>
    /// Takes back the last change.
    /// </summary>
    public void Undo()
    {
        lock (_context.Document.DocumentLocker)
        {
            _textBox.Undo();
        }

        Update();
    }

    /// <summary>
    /// Makes the last change that was taken back again.
    /// </summary>
    public void Redo()
    {
        lock (_context.Document.DocumentLocker)
        {
            _textBox.Redo();
        }

        Update();
    }

    /// <summary>
    /// Handles a click at <paramref name="point"/>, the <paramref name="clickCount"/>th in quick succession.
    /// </summary>
    public void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount) => Press(point, modifiers, clickCount);

    /// <summary>
    /// Handles the start of a drag at <paramref name="point"/>, with the <paramref name="clickCount"/>th press in quick
    /// succession.
    /// </summary>
    public void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => _isDraggingScrollBar = Press(point, modifiers, clickCount);

    /// <summary>
    /// Handles the pointer moving to <paramref name="point"/> during a drag that started over the control.
    /// </summary>
    public void Drag(in PdfPoint point)
    {
        if (_isDraggingScrollBar)
        {
            _textBox.DragScrollBar(point);
            IsChanged = true;
        }
        else if (_selectionUnit == PdfPanelTextSelectionUnit.Word)
        {
            _textBox.ExtendSelectionByWord(point);
            Update();
        }
        else
        {
            MoveTo(point, extendsSelection: true);
        }
    }

    /// <summary>
    /// Returns whether <paramref name="point"/> is over the scroll bar.
    /// </summary>
    public bool IsOverScrollBar(in PdfPoint point) => _textBox.IsOverScrollBar(point);

    /// <summary>
    /// Scrolls the lines by <paramref name="distance"/>, positive towards the end.
    /// </summary>
    public void Scroll(float distance)
    {
        _textBox.ScrollBy(distance);
        IsChanged = true;
    }

    /// <summary>
    /// Takes hold of the scroll bar at <paramref name="point"/>, or with a double-click selects the word there and
    /// otherwise moves the caret, and returns whether it is the scroll bar.
    /// </summary>
    private bool Press(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        if (_textBox.GrabScrollBar(point))
        {
            IsChanged = true;
            return true;
        }

        _selectionUnit = PdfPanelText.GetSelectionUnit(clickCount);

        if (_selectionUnit == PdfPanelTextSelectionUnit.Word)
        {
            _textBox.SelectWord(point);
            Update();
        }
        else
        {
            MoveTo(point, extendsSelection: (modifiers & PdfPanelKeyModifiers.Shift) != 0);
        }

        return false;
    }

    private void MoveTo(in PdfPoint point, bool extendsSelection)
    {
        _textBox.MoveTo(point, extendsSelection);
        Update();
    }

    private void Update()
    {
        IsChanged = true;
        _isCaretOutdated = true;
    }
}
