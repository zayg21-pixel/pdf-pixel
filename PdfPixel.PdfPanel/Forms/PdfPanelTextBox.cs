using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// A text field of one line while it is edited, with a caret, a selection and a scroll position of its own. Positions are
/// in the space of the box, whose y axis points up.
/// </summary>
internal sealed class PdfPanelTextBox
{
    private readonly PdfFieldBox _box;
    private readonly PdfFieldTextContent _content;
    private readonly int? _maximumLength;
    private readonly bool _acceptsOnlyFittingText;
    private int _anchorIndex;
    private int _caretIndex;
    private float _scrollOffset;

    /// <summary>
    /// Initializes the text box of <paramref name="field"/> in <paramref name="box"/>, with the caret before
    /// <paramref name="text"/>.
    /// </summary>
    public PdfPanelTextBox(PdfFieldBox box, PdfFieldTextStyle style, PdfTextFormField field, string text)
    {
        _box = box;
        _content = new PdfFieldTextContent(style, box.ContentBox) { Text = text };
        _maximumLength = field.MaximumLength;
        _acceptsOnlyFittingText = (field.Flags & PdfFormFieldFlags.DoNotScroll) != 0;
        CaretPaint = style.TextPaint;
    }

    /// <summary>
    /// Text as edited so far.
    /// </summary>
    public string Text => _content.Text;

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
            enteredText = TakeCharacters(text, _maximumLength.Value - CountCharacters(keptText));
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
            _caretIndex = isForward ? _content.GetNextIndex(_caretIndex) : _content.GetPreviousIndex(_caretIndex);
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
            index = isForward ? _content.GetNextIndex(_caretIndex) : _content.GetPreviousIndex(_caretIndex);
        }

        SetCaret(index, extendsSelection);
    }

    /// <summary>
    /// Moves the caret to the start of the text, or to its end.
    /// </summary>
    public void MoveToEdge(bool isForward, bool extendsSelection) => SetCaret(isForward ? Text.Length : 0, extendsSelection);

    /// <summary>
    /// Moves the caret to the place nearest to <paramref name="point"/>.
    /// </summary>
    public void MoveTo(in PdfPoint point, bool extendsSelection)
        => SetCaret(_content.GetTextIndex(new PdfPoint(point.X + _scrollOffset, point.Y)), extendsSelection);

    /// <summary>
    /// Selects the whole text, without scrolling to its end.
    /// </summary>
    public void SelectAll()
    {
        _anchorIndex = 0;
        _caretIndex = Text.Length;
    }

    /// <summary>
    /// Returns the place of the caret, a rectangle without width, or <see langword="null"/> while text is selected.
    /// </summary>
    public PdfRectangle? GetCaretBounds()
    {
        if (_anchorIndex != _caretIndex)
        {
            return null;
        }

        PdfRectangle bounds = _content.GetCaretBounds(_caretIndex);
        float x = bounds.Left - _scrollOffset;

        return new PdfRectangle(x, Math.Max(bounds.Top, _box.ContentBox.Top), x, Math.Min(bounds.Bottom, _box.ContentBox.Bottom));
    }

    /// <summary>
    /// Draws the box and the text, with <paramref name="selectionPaint"/> over the selection.
    /// </summary>
    public void Draw(IPdfCommandProcessor processor, PdfPaint selectionPaint)
    {
        _box.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
        processor.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(-_scrollOffset, 0f)));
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
    }

    private void SetCaret(int index, bool extendsSelection)
    {
        _caretIndex = index;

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
        float caretX = _content.GetCaretBounds(_caretIndex).Left;
        float maximumOffset = Math.Max(_content.TextBounds.Right - textArea.Right, 0f);

        _scrollOffset = Math.Min(_scrollOffset, caretX - textArea.Left);
        _scrollOffset = Math.Max(_scrollOffset, caretX - textArea.Right);
        _scrollOffset = Math.Max(Math.Min(_scrollOffset, maximumOffset), 0f);
    }

    private static int CountCharacters(string text)
    {
        int count = 0;

        for (int index = 0; index < text.Length; index += GetCharacterLength(text, index))
        {
            count++;
        }

        return count;
    }

    private static string TakeCharacters(string text, int count)
    {
        int length = 0;

        for (int taken = 0; taken < count && length < text.Length; taken++)
        {
            length += GetCharacterLength(text, length);
        }

        return text.Substring(0, length);
    }

    private static int GetCharacterLength(string text, int index) => (char.IsSurrogatePair(text, index)) ? 2 : 1;
}
