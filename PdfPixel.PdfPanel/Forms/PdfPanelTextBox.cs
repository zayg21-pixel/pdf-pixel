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
    private readonly PdfFieldBox _box;
    private readonly PdfFieldTextContent _content;
    private readonly int? _maximumLength;
    private readonly bool _acceptsOnlyFittingText;
    private readonly int? _cellCount;
    private int _anchorIndex;
    private int _caretIndex;
    private float? _lineMoveX;
    private float _horizontalOffset;
    private float _verticalOffset;

    /// <summary>
    /// Initializes the text box of <paramref name="field"/> in <paramref name="box"/>, with the caret before
    /// <paramref name="text"/>.
    /// </summary>
    public PdfPanelTextBox(PdfFieldBox box, PdfFieldTextStyle style, PdfTextFormField field, string text)
    {
        _box = box;
        _content = new PdfFieldTextContent(style, box.ContentBox, field) { Text = text };
        _maximumLength = field.MaximumLength;
        _cellCount = field.CellCount;
        _acceptsOnlyFittingText = (field.Flags & PdfFormFieldFlags.DoNotScroll) != 0;
        IsMultiline = (field.Flags & PdfFormFieldFlags.Multiline) != 0;
        CaretPaint = style.TextPaint;
    }

    /// <summary>
    /// Text as edited so far.
    /// </summary>
    public string Text => _content.Text;

    /// <summary>
    /// Whether the text can have several lines.
    /// </summary>
    public bool IsMultiline { get; }

    /// <summary>
    /// Whether the lines take more room than the box has.
    /// </summary>
    public bool CanScroll => GetMaximumVerticalOffset() > 0f;

    /// <summary>
    /// Paint of the caret, which has the color of the text.
    /// </summary>
    public PdfPaint CaretPaint { get; }

    /// <summary>
    /// Replaces the selection with <paramref name="text"/>, or inserts it at the caret: as much of it as the maximum length
    /// leaves room for, and nothing when the field takes only text that fits and it would not.
    /// </summary>
    public void EnterText(string text)
    {
        int start = Math.Min(_anchorIndex, _caretIndex);
        int end = Math.Max(_anchorIndex, _caretIndex);
        string previousText = Text;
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
    }

    /// <summary>
    /// Removes the selection, or the character before or after the caret when nothing is selected.
    /// </summary>
    public void Delete(bool isForward)
    {
        if (_anchorIndex == _caretIndex)
        {
            _caretIndex = GetAdjacentIndex(isForward);
        }

        int start = Math.Min(_anchorIndex, _caretIndex);
        int end = Math.Max(_anchorIndex, _caretIndex);

        if (start != end)
        {
            _content.Text = Text.Remove(start, end - start);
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

        SetCaret(index, extendsSelection);
    }

    /// <summary>
    /// Moves the caret to the start of its line, or to the end.
    /// </summary>
    public void MoveToLineEdge(bool isForward, bool extendsSelection)
        => SetCaret(isForward ? _content.GetLineEnd(_caretIndex) : _content.GetLineStart(_caretIndex), extendsSelection);

    /// <summary>
    /// Moves the caret to the next line, or to the previous one. Several moves in a row keep to the horizontal place the
    /// first one started at.
    /// </summary>
    public void MoveLine(bool isForward, bool extendsSelection)
    {
        float x = _lineMoveX ?? _content.GetCaretBounds(_caretIndex).Left;

        SetCaret(_content.GetTextIndexInLine(_caretIndex, isForward ? 1 : -1, x), extendsSelection);
        _lineMoveX = x;
    }

    /// <summary>
    /// Moves the caret to the place nearest to <paramref name="point"/>.
    /// </summary>
    public void MoveTo(in PdfPoint point, bool extendsSelection)
        => SetCaret(_content.GetTextIndex(new PdfPoint(point.X + _horizontalOffset, point.Y - _verticalOffset)), extendsSelection);

    /// <summary>
    /// Selects the whole text, without scrolling to its end.
    /// </summary>
    public void SelectAll()
    {
        _anchorIndex = 0;
        _caretIndex = Text.Length;
        _lineMoveX = null;
    }

    /// <summary>
    /// Scrolls the lines by <paramref name="distance"/>, positive towards the end.
    /// </summary>
    public void ScrollBy(float distance) => _verticalOffset = Math.Max(Math.Min(_verticalOffset + distance, GetMaximumVerticalOffset()), 0f);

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
        PdfRectangle contentBox = _box.ContentBox;
        float top = Math.Max(bounds.Top + _verticalOffset, contentBox.Top);
        float bottom = Math.Min(bounds.Bottom + _verticalOffset, contentBox.Bottom);

        if (top >= bottom)
        {
            return null;
        }

        // Spaces at the end of a wrapped line can reach out of the box.
        float x = Math.Max(contentBox.Left, Math.Min(bounds.Left - _horizontalOffset, contentBox.Right));

        return new PdfRectangle(x, top, x, bottom);
    }

    /// <summary>
    /// Draws the box and the text, with a scroll bar when the lines can scroll.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="selectionPaint">The paint drawn over the selection.</param>
    /// <param name="unit">One point at a zoom of 100%.</param>
    public void Draw(IPdfCommandProcessor processor, PdfPaint selectionPaint, float unit)
    {
        _box.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        if (_cellCount != null)
        {
            _box.DrawCellDividers(processor, _cellCount.Value);
        }

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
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

        float maximumOffset = GetMaximumVerticalOffset();

        if (maximumOffset > 0f)
        {
            float visibleFraction = _content.TextArea.Height / _content.TextBounds.Height;
            PdfPanelScrollBar.Draw(processor, _box.ContentBox, _verticalOffset / maximumOffset, visibleFraction, unit);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private int GetAdjacentIndex(bool isForward)
        => isForward ? PdfTextCharacters.GetNextIndex(Text, _caretIndex) : PdfTextCharacters.GetPreviousIndex(Text, _caretIndex);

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
        PdfRectangle caret = _content.GetCaretBounds(_caretIndex);

        if (IsMultiline)
        {
            _verticalOffset = Math.Max(_verticalOffset, textArea.Top - caret.Top);
            _verticalOffset = Math.Min(_verticalOffset, textArea.Bottom - caret.Bottom);
            ScrollBy(0f);
            return;
        }

        float maximumOffset = Math.Max(_content.TextBounds.Right - textArea.Right, 0f);

        _horizontalOffset = Math.Min(_horizontalOffset, caret.Left - textArea.Left);
        _horizontalOffset = Math.Max(_horizontalOffset, caret.Left - textArea.Right);
        _horizontalOffset = Math.Max(Math.Min(_horizontalOffset, maximumOffset), 0f);
    }

    private float GetMaximumVerticalOffset() => IsMultiline ? Math.Max(_content.TextArea.Top - _content.TextBounds.Top, 0f) : 0f;
}
