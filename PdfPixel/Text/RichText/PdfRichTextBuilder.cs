using System.Collections.Generic;
using System.Text;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Collects the characters and paragraphs of a <see cref="PdfRichText"/>, and leaves out the white space markup is
/// formatted with.
/// </summary>
internal sealed class PdfRichTextBuilder
{
    private const char Space = ' ';
    private const char LineFeed = '\n';
    private const char CarriageReturn = '\r';
    private const char Tab = '\t';

    private readonly StringBuilder _text = new();
    private readonly List<PdfRichTextStyle> _styles = [];
    private readonly List<PdfRichTextParagraph> _paragraphs = [];
    private PdfRichTextStyle? _pendingSpaceStyle;
    private int _paragraphStart;

    /// <summary>
    /// The style of the open paragraph, or <see langword="null"/> when none is open.
    /// </summary>
    public PdfRichTextParagraphStyle? ParagraphStyle { get; private set; }

    public void StartParagraph(PdfRichTextParagraphStyle style)
    {
        CloseParagraph();
        ParagraphStyle = style;
    }

    /// <summary>
    /// Ends the open paragraph, also when it is empty. A line break at its end is not followed by another line.
    /// </summary>
    public void EndParagraph(PdfRichTextStyle style)
    {
        if (ParagraphStyle == null)
        {
            return;
        }

        if (IsParagraphEmpty())
        {
            Append(LineFeed, style);
        }
        else if (_text[_text.Length - 1] != LineFeed)
        {
            Append(LineFeed, _styles[_styles.Count - 1]);
        }

        _paragraphs.Add(new PdfRichTextParagraph(_text.Length - _paragraphStart, ParagraphStyle));
        _paragraphStart = _text.Length;
        ParagraphStyle = null;
        _pendingSpaceStyle = null;
    }

    /// <summary>
    /// Ends the open paragraph, or discards it when it is empty.
    /// </summary>
    public void CloseParagraph()
    {
        if (!IsParagraphEmpty())
        {
            EndParagraph(_styles[_styles.Count - 1]);
        }

        ParagraphStyle = null;
        _pendingSpaceStyle = null;
    }

    /// <summary>
    /// Adds text as it is in the markup, where a carriage return stands for a line break.
    /// </summary>
    public void AppendText(string value, PdfRichTextElementState state)
    {
        int index = 0;

        if (ParagraphStyle == null)
        {
            index = GetSpaceEnd(value, 0);

            if (index == value.Length)
            {
                return;
            }

            StartParagraph(state.ParagraphStyle);
        }

        while (index < value.Length)
        {
            char character = value[index];

            if (IsSpace(character))
            {
                int spaceEnd = GetSpaceEnd(value, index);
                AppendSpaces(value, index, spaceEnd, state.Style);
                index = spaceEnd;
            }
            else if (character == CarriageReturn)
            {
                AppendLineBreak(state);
                index++;
            }
            else
            {
                AppendPendingSpace();
                Append(character, state.Style);
                index++;
            }
        }
    }

    public void AppendLineBreak(PdfRichTextElementState state)
    {
        OpenParagraph(state);
        _pendingSpaceStyle = null;
        Append(LineFeed, state.Style);
    }

    public void AppendTabs(PdfRichTextElementState state)
    {
        OpenParagraph(state);
        _pendingSpaceStyle = null;

        for (int index = 0; index < state.TabCount; index++)
        {
            Append(Tab, state.Style);
        }
    }

    public PdfRichText Build(string source, PdfRichTextElementState state)
    {
        CloseParagraph();

        if (_paragraphs.Count == 0)
        {
            _paragraphs.Add(new PdfRichTextParagraph(0, state.ParagraphStyle));
        }
        else
        {
            PdfRichTextParagraph lastParagraph = _paragraphs[_paragraphs.Count - 1];

            _paragraphs[_paragraphs.Count - 1] = new PdfRichTextParagraph(lastParagraph.TextLength - 1, lastParagraph.Style);
            _styles.RemoveAt(_styles.Count - 1);
            _text.Length--;
        }

        return new PdfRichText(source, hasMarkup: true, _text.ToString(), _styles, _paragraphs);
    }

    private void OpenParagraph(PdfRichTextElementState state)
    {
        if (ParagraphStyle == null)
        {
            StartParagraph(state.ParagraphStyle);
        }
    }

    private bool IsParagraphEmpty() => _text.Length == _paragraphStart;

    // XFA reduces all white space to one space. Acrobat draws every space typed into the text, and writes them without
    // xfa-spacerun. Only white space with a line feed or a tab is taken as formatting of the markup.
    private void AppendSpaces(string value, int start, int end, PdfRichTextStyle style)
    {
        bool isFormatting = value.IndexOf(LineFeed, start, end - start) >= 0 || value.IndexOf(Tab, start, end - start) >= 0;

        if (!isFormatting)
        {
            _pendingSpaceStyle = null;

            for (int index = start; index < end; index++)
            {
                Append(Space, style);
            }
        }
        else if (!IsParagraphEmpty() &&!IsSpace(_text[_text.Length - 1]))
        {
            _pendingSpaceStyle ??= style;
        }
    }

    private void AppendPendingSpace()
    {
        if (_pendingSpaceStyle != null)
        {
            Append(Space, _pendingSpaceStyle);
            _pendingSpaceStyle = null;
        }
    }

    private void Append(char character, PdfRichTextStyle style)
    {
        _text.Append(character);
        _styles.Add(style);
    }

    private static int GetSpaceEnd(string value, int start)
    {
        int end = start;

        while (end < value.Length && IsSpace(value[end]))
        {
            end++;
        }

        return end;
    }

    private static bool IsSpace(char character) => character is Space or LineFeed or Tab;
}
