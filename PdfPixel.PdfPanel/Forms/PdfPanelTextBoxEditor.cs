using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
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
        _textBox = new PdfPanelTextBox(box, style, field, field.Value?.DecodePdfString() ?? string.Empty);
        _originalText = _textBox.Text;
        _originalValue = field.Value;
    }

    /// <inheritdoc />
    public override bool IsFieldChanged => _field.Value != _originalValue;

    /// <inheritdoc />
    public override bool IsTextEditor => true;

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

        PdfMatrix uprightToPage = GetUprightToPageMatrix();
        PdfPoint start = uprightToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Top));
        PdfPoint end = uprightToPage.MapPoint(new PdfPoint(bounds.Value.Left, bounds.Value.Bottom));
        PdfRectangle caret = new(start.X, start.Y, end.X, end.Y);

        if (_isCaretOutdated || caret != _shownCaret)
        {
            Context.Caret.Show(Widget.PageAnnotation.Page.PageNumber, start, end, _textBox.CaretPaint);
            _shownCaret = caret;
            _isCaretOutdated = false;
        }
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor, float unit) => _textBox.Draw(processor, Context.Text.SelectionPaint, unit);

    /// <inheritdoc />
    public override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        if (modifiers is not (PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift))
        {
            return false;
        }

        bool isShiftHeld = modifiers == PdfPanelKeyModifiers.Shift;

        switch (key)
        {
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
    public override void Click(in PdfPanelPointerPosition position, PdfPanelKeyModifiers modifiers)
        => MoveTo(position, extendsSelection: (modifiers & PdfPanelKeyModifiers.Shift) != 0);

    /// <inheritdoc />
    public override void StartDrag(PdfPanelDragEventArgs args, PdfPanelKeyModifiers modifiers)
    {
        MoveTo(args.StartPosition, extendsSelection: (modifiers & PdfPanelKeyModifiers.Shift) != 0);
        Drag(args);
    }

    /// <inheritdoc />
    public override void Drag(PdfPanelDragEventArgs args)
    {
        MoveTo(args.Position, extendsSelection: true);
        args.Cursor = PdfPanelCursor.IBeam;
    }

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPanelPointerPosition position) => _textBox.CanScroll && Contains(position);

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPanelPointerPosition? pointerPosition)
    {
        _textBox.ScrollBy(GetUprightDistance(distance));
        IsChanged = true;
    }

    /// <inheritdoc />
    protected override void Write()
    {
        _field.SetText(_textBox.Text.EncodePdfString());
        _originalText = _textBox.Text;
        _originalValue = _field.Value;
    }

    private void MoveTo(in PdfPanelPointerPosition position, bool extendsSelection)
    {
        PdfPoint? point = GetUprightPoint(position);

        if (point != null)
        {
            _textBox.MoveTo(point.Value, extendsSelection);
            Update();
        }
    }

    private void Update()
    {
        IsChanged = true;
        _isCaretOutdated = true;
    }
}
