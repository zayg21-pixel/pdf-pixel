using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Text;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// A text field while it is edited, with a caret, a selection and a scroll position of its own. Positions are in the space
/// of the box, whose y axis points up.
/// </summary>
internal sealed class PdfPanelTextBox
{
    private const string Space = " ";

    private readonly PdfFieldBox _box;
    private readonly PdfRectangle _area;
    private readonly PdfFieldTextContent _content;
    private readonly PdfPanelScrollBar _scrollBar;
    private readonly int? _maximumLength;
    private readonly bool _acceptsOnlyFittingText;
    private readonly int? _cellCount;
    private readonly bool _isPassword;
    private readonly PdfPanelTextHistory _history = new();
    private int _anchorIndex;
    private int _caretIndex;
    private float? _lineMoveX;
    private int _selectedWordStart;
    private int _selectedWordEnd;
    private float _horizontalOffset;
    private float _verticalOffset;

    /// <summary>
    /// Initializes the text box of <paramref name="field"/> in <paramref name="box"/>, a part of <paramref name="space"/>,
    /// with the caret before <paramref name="text"/>.
    /// </summary>
    public PdfPanelTextBox(PdfPanelFieldSpace space, PdfFieldBox box, PdfFieldTextStyle style, PdfTextFormField field, string text)
    {
        _box = box;
        _area = box.ContentBox;
        _content = new PdfFieldTextContent(style, _area, field) { Text = text };
        _scrollBar = new PdfPanelScrollBar(space, _area);
        _maximumLength = field.MaximumLength;
        _cellCount = field.CellCount;
        _acceptsOnlyFittingText = (field.Flags & PdfFormFieldFlags.DoNotScroll) != 0;
        _isPassword = (field.Flags & PdfFormFieldFlags.Password) != 0;
        IsMultiline = (field.Flags & PdfFormFieldFlags.Multiline) != 0;
    }

    /// <summary>
    /// Initializes a text box of one line in <paramref name="area"/>, a part of <paramref name="box"/>, with the caret before
    /// <paramref name="text"/>.
    /// </summary>
    public PdfPanelTextBox(PdfPanelFieldSpace space, PdfFieldBox box, in PdfRectangle area, PdfFieldTextStyle style, string text)
    {
        _box = box;
        _area = area;
        _content = new PdfFieldTextContent(style, _area) { Text = text };
        _scrollBar = new PdfPanelScrollBar(space, _area);
    }

    /// <summary>
    /// Text as edited so far.
    /// </summary>
    public string Text => _content.Text;

    /// <summary>
    /// The selected text, which is empty when nothing is selected, and for a password.
    /// </summary>
    public string SelectedText
    {
        get
        {
            if (_isPassword)
            {
                return string.Empty;
            }

            return Text.Substring(Math.Min(_anchorIndex, _caretIndex), Math.Abs(_anchorIndex - _caretIndex));
        }
    }

    /// <summary>
    /// Whether there is a change to undo.
    /// </summary>
    public bool CanUndo => _history.CanUndo;

    /// <summary>
    /// Whether there is an undone change to redo.
    /// </summary>
    public bool CanRedo => _history.CanRedo;

    /// <summary>
    /// Whether the text can have several lines.
    /// </summary>
    public bool IsMultiline { get; }

    /// <summary>
    /// Whether the lines take more room than the box has.
    /// </summary>
    public bool CanScroll => GetMaximumVerticalOffset() > 0f;

    /// <summary>
    /// Replaces the selection with <paramref name="text"/>, or inserts it at the caret: as much of it as the maximum length
    /// leaves room for, and nothing when the field takes only text that fits and it would not.
    /// </summary>
    public void EnterText(string text)
    {
        int start = Math.Min(_anchorIndex, _caretIndex);
        int end = Math.Max(_anchorIndex, _caretIndex);
        string previousText = Text;
        PdfPanelTextState previousState = CreateState();
        string keptText = previousText.Remove(start, end - start);
        string enteredText = text;

        if (_maximumLength != null)
        {
            enteredText = PdfTextCharacters.Take(text, _maximumLength.Value - PdfTextCharacters.Count(keptText));
        }

        if (enteredText.Length == 0)
        {
            return;
        }

        _content.Text = keptText.Insert(start, enteredText);

        if (_acceptsOnlyFittingText && !_content.Fits)
        {
            _content.Text = previousText;
            return;
        }

        // From the end, as a line break can take less room in the text than it was entered with.
        SetCaret(Text.Length - (keptText.Length - start), extendsSelection: false);

        bool startsWord = start > 0 && char.IsWhiteSpace(previousText[start - 1]) && !char.IsWhiteSpace(enteredText[0]);
        _history.Add(previousState, PdfPanelTextChange.Typing, startsStep: start != end || startsWord);
    }

    /// <summary>
    /// Enters <paramref name="text"/> as <see cref="EnterText"/> does, without control characters. In a field of one line, a
    /// line break at the end is left out and the others become spaces.
    /// </summary>
    public void Paste(string text)
    {
        string[] lines = PdfTextCharacters.SplitLines(text);
        int lineCount = lines.Length;

        if (!IsMultiline && lineCount > 1 && lines[lineCount - 1].Length == 0)
        {
            lineCount--;
        }

        for (int index = 0; index < lineCount; index++)
        {
            lines[index] = PdfTextCharacters.RemoveControlCharacters(lines[index]);
        }

        _history.EndStep();
        EnterText(string.Join(IsMultiline ? PdfTextCharacters.LineBreak : Space, lines, 0, lineCount));
        _history.EndStep();
    }

    /// <summary>
    /// Takes back the last change, if there is one.
    /// </summary>
    public void Undo()
    {
        if (_history.CanUndo)
        {
            Restore(_history.Undo(CreateState()));
        }
    }

    /// <summary>
    /// Makes the last change that was taken back again, if there is one.
    /// </summary>
    public void Redo()
    {
        if (_history.CanRedo)
        {
            Restore(_history.Redo(CreateState()));
        }
    }

    /// <summary>
    /// Removes the selection, or the character before or after the caret when nothing is selected.
    /// </summary>
    public void Delete(bool isForward)
    {
        PdfPanelTextState previousState = CreateState();
        bool removesSelection = _anchorIndex != _caretIndex;

        if (!removesSelection)
        {
            _caretIndex = GetAdjacentIndex(isForward);
        }

        int start = Math.Min(_anchorIndex, _caretIndex);
        int end = Math.Max(_anchorIndex, _caretIndex);

        if (start != end)
        {
            _content.Text = Text.Remove(start, end - start);
            _history.Add(previousState, isForward ? PdfPanelTextChange.Delete : PdfPanelTextChange.Backspace, removesSelection);
        }

        if (removesSelection)
        {
            _history.EndStep();
        }

        SetCaret(start, extendsSelection: false);
    }

    /// <summary>
    /// Moves the caret by one character, or to the end of the selection in that direction unless it extends it.
    /// </summary>
    public void Move(bool isForward, bool extendsSelection)
    {
        int index;

        if (_anchorIndex != _caretIndex && !extendsSelection)
        {
            index = isForward ? Math.Max(_anchorIndex, _caretIndex) : Math.Min(_anchorIndex, _caretIndex);
        }
        else
        {
            index = GetAdjacentIndex(isForward);
        }

        MoveCaret(index, extendsSelection);
    }

    /// <summary>
    /// Moves the caret to the start of its line, or to the end.
    /// </summary>
    public void MoveToLineEdge(bool isForward, bool extendsSelection)
        => MoveCaret(isForward ? _content.GetLineEnd(_caretIndex) : _content.GetLineStart(_caretIndex), extendsSelection);

    /// <summary>
    /// Moves the caret to the start of the next word, or of the previous one. A password is one word, as its dots do not show
    /// where the words are.
    /// </summary>
    public void MoveWord(bool isForward, bool extendsSelection)
    {
        if (_isPassword)
        {
            MoveToTextEdge(isForward, extendsSelection);
            return;
        }

        int index = isForward ? PdfTextCharacters.GetNextWordIndex(Text, _caretIndex) : PdfTextCharacters.GetPreviousWordIndex(Text, _caretIndex);

        MoveCaret(index, extendsSelection);
    }

    /// <summary>
    /// Moves the caret to the start of the text, or to the end.
    /// </summary>
    public void MoveToTextEdge(bool isForward, bool extendsSelection) => MoveCaret(isForward ? Text.Length : 0, extendsSelection);

    /// <summary>
    /// Moves the caret to the next line, or to the previous one. Several moves in a row keep to the horizontal place the
    /// first one started at.
    /// </summary>
    public void MoveLine(bool isForward, bool extendsSelection)
    {
        float x = _lineMoveX ?? _content.GetCaretBounds(_caretIndex).Left;

        MoveCaret(_content.GetTextIndexInLine(_caretIndex, isForward ? 1 : -1, x), extendsSelection);
        _lineMoveX = x;
    }

    /// <summary>
    /// Moves the caret to the place nearest to <paramref name="point"/>.
    /// </summary>
    public void MoveTo(in PdfPoint point, bool extendsSelection)
        => MoveCaret(GetTextIndex(point), extendsSelection);

    /// <summary>
    /// Selects the word at <paramref name="point"/>, the whole text of a password.
    /// </summary>
    public void SelectWord(in PdfPoint point)
    {
        int? characterIndex = GetCharacterIndex(point);

        // Without a character, on an empty line, only the caret moves.
        _selectedWordStart = (characterIndex != null) ? GetWordStart(characterIndex.Value) : GetTextIndex(point);
        _selectedWordEnd = (characterIndex != null) ? GetWordEnd(characterIndex.Value) : _selectedWordStart;

        MoveCaret(_selectedWordStart, extendsSelection: false);
        MoveCaret(_selectedWordEnd, extendsSelection: true);
    }

    /// <summary>
    /// Selects by whole words from the one <see cref="SelectWord"/> selected up to the one at <paramref name="point"/>.
    /// </summary>
    public void ExtendSelectionByWord(in PdfPoint point)
    {
        int? characterIndex = GetCharacterIndex(point);
        int start = (characterIndex != null) ? GetWordStart(characterIndex.Value) : GetTextIndex(point);
        int end = (characterIndex != null) ? GetWordEnd(characterIndex.Value) : start;
        bool isBefore = start < _selectedWordStart;

        MoveCaret(isBefore ? _selectedWordEnd : _selectedWordStart, extendsSelection: false);
        MoveCaret(isBefore ? start : Math.Max(end, _selectedWordEnd), extendsSelection: true);
    }

    /// <summary>
    /// Selects the whole text, without scrolling to its end.
    /// </summary>
    public void SelectAll()
    {
        _anchorIndex = 0;
        _caretIndex = Text.Length;
        _lineMoveX = null;
        _history.EndStep();
    }

    /// <summary>
    /// Scrolls the lines by <paramref name="distance"/>, positive towards the end.
    /// </summary>
    public void ScrollBy(float distance) => _verticalOffset = Math.Max(Math.Min(_verticalOffset + distance, GetMaximumVerticalOffset()), 0f);

    /// <summary>
    /// Returns whether <paramref name="point"/> is over the scroll bar.
    /// </summary>
    public bool IsOverScrollBar(in PdfPoint point) => CanScroll && _scrollBar.Contains(point);

    /// <summary>
    /// Takes hold of the scroll bar at <paramref name="point"/>, and returns whether it is there. Next to its thumb, the lines
    /// scroll to the point.
    /// </summary>
    public bool GrabScrollBar(in PdfPoint point)
    {
        if (!IsOverScrollBar(point))
        {
            return false;
        }

        _scrollBar.Grab(point, GetScrollPosition(), GetVisibleFraction());
        DragScrollBar(point);

        return true;
    }

    /// <summary>
    /// Scrolls to where the scroll bar is dragged to with <paramref name="point"/>.
    /// </summary>
    public void DragScrollBar(in PdfPoint point)
        => _verticalOffset = _scrollBar.GetPosition(point, GetVisibleFraction()) * GetMaximumVerticalOffset();

    /// <summary>
    /// Returns the visible place of the caret, a rectangle without width, or <see langword="null"/> while text is selected or
    /// the caret is scrolled out of the box.
    /// </summary>
    public PdfRectangle? GetCaretBounds()
    {
        if (_anchorIndex != _caretIndex)
        {
            return null;
        }

        PdfRectangle bounds = _content.GetCaretBounds(_caretIndex);
        float top = Math.Max(bounds.Top + _verticalOffset, _area.Top);
        float bottom = Math.Min(bounds.Bottom + _verticalOffset, _area.Bottom);

        if (top >= bottom)
        {
            return null;
        }

        // Spaces at the end of a wrapped line can reach out of the box.
        float x = Math.Max(_area.Left, Math.Min(bounds.Left - _horizontalOffset, _area.Right));

        return new PdfRectangle(x, top, x, bottom);
    }

    /// <summary>
    /// Draws the box and the text, with a scroll bar when the lines can scroll.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="selectionPaint">The paint drawn over the selection.</param>
    public void Draw(IPdfCommandProcessor processor, PdfPaint selectionPaint)
    {
        _box.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        if (_cellCount != null)
        {
            _box.DrawCellDividers(processor, _cellCount.Value);
        }

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
        processor.ClipRectangle(_area);
        processor.Process(SaveStateCommand.Instance);
        processor.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(-_horizontalOffset, _verticalOffset)));
        _content.Draw(processor);

        int start = Math.Min(_anchorIndex, _caretIndex);
        int length = Math.Abs(_anchorIndex - _caretIndex);

        foreach (PdfRectangle bounds in _content.GetBounds(start, length))
        {
            PdfPathBuilder builder = new();
            builder.AddRect(bounds);
            processor.Process(new DrawPathCommand(builder.ToPath(), selectionPaint));
        }

        processor.Process(RestoreStateCommand.Instance);

        if (CanScroll)
        {
            _scrollBar.Draw(processor, GetScrollPosition(), GetVisibleFraction());
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private PdfPoint GetContentPoint(in PdfPoint point) => new(point.X + _horizontalOffset, point.Y - _verticalOffset);

    private int GetTextIndex(in PdfPoint point) => _content.GetTextIndex(GetContentPoint(point));

    /// <summary>
    /// Returns the index of the character at <paramref name="point"/>, the last one of the line after its end, or
    /// <see langword="null"/> on an empty line.
    /// </summary>
    private int? GetCharacterIndex(in PdfPoint point)
    {
        PdfPoint contentPoint = GetContentPoint(point);
        int index = _content.GetTextIndex(contentPoint);
        int previousIndex = PdfTextCharacters.GetPreviousIndex(Text, index);
        bool isAtLineEnd = index == _content.GetLineEnd(index);

        if (index > _content.GetLineStart(index)
            && (isAtLineEnd || _content.GetBounds(previousIndex, index - previousIndex)[0].Right > contentPoint.X))
        {
            return previousIndex;
        }

        return isAtLineEnd ? null : index;
    }

    private int GetWordStart(int characterIndex) => _isPassword ? 0 : PdfTextCharacters.GetWordStart(Text, characterIndex);

    private int GetWordEnd(int characterIndex) => _isPassword ? Text.Length : PdfTextCharacters.GetWordEnd(Text, characterIndex);

    private int GetAdjacentIndex(bool isForward)
        => isForward ? PdfTextCharacters.GetNextIndex(Text, _caretIndex) : PdfTextCharacters.GetPreviousIndex(Text, _caretIndex);

    private PdfPanelTextState CreateState() => new(Text, _anchorIndex, _caretIndex);

    private void Restore(PdfPanelTextState state)
    {
        _content.Text = state.Text;
        _anchorIndex = state.AnchorIndex;
        SetCaret(state.CaretIndex, extendsSelection: true);
    }

    private void MoveCaret(int index, bool extendsSelection)
    {
        _history.EndStep();
        SetCaret(index, extendsSelection);
    }

    private void SetCaret(int index, bool extendsSelection)
    {
        _caretIndex = index;
        _lineMoveX = null;

        if (!extendsSelection)
        {
            _anchorIndex = index;
        }

        ScrollToCaret();
    }

    /// <summary>
    /// Scrolls as little as needed to show the caret, and back when the text leaves room at its end.
    /// </summary>
    private void ScrollToCaret()
    {
        PdfRectangle textArea = _content.TextArea;
        PdfRectangle caret = GetScrolledBounds();

        if (IsMultiline)
        {
            _verticalOffset = Math.Max(_verticalOffset, textArea.Top - caret.Top);
            _verticalOffset = Math.Min(_verticalOffset, textArea.Bottom - caret.Bottom);
            ScrollBy(0f);
            return;
        }

        float maximumOffset = Math.Max(_content.TextBounds.Right - textArea.Right, 0f);

        _horizontalOffset = Math.Min(_horizontalOffset, caret.Left - textArea.Left);
        _horizontalOffset = Math.Max(_horizontalOffset, caret.Right - textArea.Right);
        _horizontalOffset = Math.Max(Math.Min(_horizontalOffset, maximumOffset), 0f);
    }

    /// <summary>
    /// Returns what scrolling keeps visible: the caret, or in cells the whole cell of the character next to it.
    /// </summary>
    private PdfRectangle GetScrolledBounds()
    {
        if (_cellCount == null || Text.Length == 0)
        {
            return _content.GetCaretBounds(_caretIndex);
        }

        int start = PdfTextCharacters.GetPreviousIndex(Text, _caretIndex);

        return _content.GetBounds(start, PdfTextCharacters.GetNextIndex(Text, start) - start)[0];
    }

    private float GetScrollPosition() => _verticalOffset / GetMaximumVerticalOffset();

    private float GetVisibleFraction() => _content.TextArea.Height / _content.TextBounds.Height;

    private float GetMaximumVerticalOffset() => IsMultiline ? Math.Max(_content.TextArea.Top - _content.TextBounds.Top, 0f) : 0f;
}
