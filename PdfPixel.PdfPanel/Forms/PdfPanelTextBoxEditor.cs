using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Text;
using PdfPixel.Text;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the text of a text field, and shows the caret in it.
/// </summary>
internal sealed class PdfPanelTextBoxEditor : PdfPanelFieldEditor
{
    private readonly PdfTextFormField _field;
    private readonly PdfPanelTextBox _textBox;
    private string _originalText;
    private PdfString? _originalValue;
    private bool _isCaretOutdated = true;
    private bool _isDraggingScrollBar;
    private PdfPanelTextSelectionUnit _selectionUnit;
    private PdfRectangle? _shownCaret;

    /// <summary>
    /// Initializes the editor of <paramref name="field"/>.
    /// </summary>
    public PdfPanelTextBoxEditor(
        PdfPanelContext context,
        PdfAnnotationPopup widget,
        PdfTextFormField field,
        PdfFieldBox box,
        PdfFieldTextStyle style)
        : base(context, widget)
    {
        _field = field;
        _textBox = new PdfPanelTextBox(Space, box, style, field, field.Value?.DecodePdfString() ?? string.Empty);
        _originalText = _textBox.Text;
        _originalValue = field.Value;
    }

    /// <inheritdoc />
    public override bool IsFieldChanged => _field.Value != _originalValue;

    /// <inheritdoc />
    public override bool IsTextEditor => true;

    /// <inheritdoc />
    public override PdfPanelCursor DragCursor => _isDraggingScrollBar ? PdfPanelCursor.Arrow : PdfPanelCursor.IBeam;

    /// <inheritdoc />
    public override string SelectedText => _textBox.SelectedText;

    /// <inheritdoc />
    public override bool CanUndo => _textBox.CanUndo;

    /// <inheritdoc />
    public override bool CanRedo => _textBox.CanRedo;

    /// <inheritdoc />
    protected override bool HasChanges => _textBox.Text != _originalText;

    /// <summary>
    /// Shows the caret after input and when it is in another place, and hides it while text is selected or it is scrolled out
    /// of the field.
    /// </summary>
    public override void Synchronize()
    {
        PdfRectangle? bounds = _textBox.GetCaretBounds();

        if (bounds == null)
        {
            Context.Caret.Hide();
            _shownCaret = null;
            return;
        }

        PdfMatrix spaceToPage = Space.ToPageMatrix;
        PdfPoint start = spaceToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Top));
        PdfPoint end = spaceToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Bottom));
        PdfRectangle caret = new(start.X, start.Y, end.X, end.Y);

        if (_isCaretOutdated || caret != _shownCaret)
        {
            Context.Caret.Show(Widget.PageAnnotation.Page.PageNumber, start, end);
            _shownCaret = caret;
            _isCaretOutdated = false;
        }
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor) => _textBox.Draw(processor, Context.Text.SelectionPaint);

    /// <inheritdoc />
    public override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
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
                lock (Context.Document.DocumentLocker)
                {
                    _textBox.Delete(isForward: key == PdfPanelKey.Delete);
                }

                break;
            }
            case PdfPanelKey.Enter when _textBox.IsMultiline:
            {
                return EnterText(PdfTextCharacters.LineBreak);
            }
            case PdfPanelKey.Enter when !isShiftHeld:
            {
                Commit();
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

    /// <inheritdoc />
    public override bool EnterText(string text)
    {
        lock (Context.Document.DocumentLocker)
        {
            _textBox.EnterText(text);
        }

        Update();

        return true;
    }

    /// <summary>
    /// Selects the text of a single line. Several lines are left alone, as the next character would replace them.
    /// </summary>
    public override void SelectText()
    {
        if (!_textBox.IsMultiline)
        {
            SelectAll();
        }
    }

    /// <inheritdoc />
    public override void SelectAll()
    {
        _textBox.SelectAll();
        Update();
    }

    /// <inheritdoc />
    public override void RemoveSelectedText()
    {
        if (_textBox.SelectedText.Length == 0)
        {
            return;
        }

        lock (Context.Document.DocumentLocker)
        {
            _textBox.Delete(isForward: false);
        }

        Update();
    }

    /// <inheritdoc />
    public override void Paste(string text)
    {
        lock (Context.Document.DocumentLocker)
        {
            _textBox.Paste(text);
        }

        Update();
    }

    /// <inheritdoc />
    public override void Undo()
    {
        lock (Context.Document.DocumentLocker)
        {
            _textBox.Undo();
        }

        Update();
    }

    /// <inheritdoc />
    public override void Redo()
    {
        lock (Context.Document.DocumentLocker)
        {
            _textBox.Redo();
        }

        Update();
    }

    /// <inheritdoc />
    public override void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => Press(point, modifiers, clickCount);

    /// <inheritdoc />
    public override void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => _isDraggingScrollBar = Press(point, modifiers, clickCount);

    /// <inheritdoc />
    public override void Drag(in PdfPoint point)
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

    /// <inheritdoc />
    public override bool IsOverScrollBar(in PdfPoint point) => _textBox.IsOverScrollBar(point);

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPoint point) => _textBox.CanScroll;

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPoint? pointerPoint)
    {
        _textBox.ScrollBy(distance);
        IsChanged = true;
    }

    /// <inheritdoc />
    protected override void Write()
    {
        _field.SetText(_textBox.Text.EncodePdfString());
        _originalText = _textBox.Text;
        _originalValue = _field.Value;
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
