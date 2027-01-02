using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Text with a style for each character, divided into paragraphs.
/// </summary>
public sealed class PdfRichText
{
    internal PdfRichText(
        string source,
        bool hasMarkup,
        string text,
        IReadOnlyList<PdfRichTextStyle> styles,
        IReadOnlyList<PdfRichTextParagraph> paragraphs)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        HasMarkup = hasMarkup;
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Styles = styles ?? throw new ArgumentNullException(nameof(styles));
        Paragraphs = paragraphs ?? throw new ArgumentNullException(nameof(paragraphs));
    }

    /// <summary>
    /// Gets the markup as written in the document.
    /// </summary>
    public string Source { get; }

    /// <summary>
    /// Gets whether <see cref="Source"/> is valid markup. When it is not, <see cref="Text"/> is the same as
    /// <see cref="Source"/>.
    /// </summary>
    public bool HasMarkup { get; }

    /// <summary>
    /// Gets the text, with a line break between two paragraphs.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the style of each place in <see cref="Text"/>.
    /// </summary>
    public IReadOnlyList<PdfRichTextStyle> Styles { get; }

    /// <summary>
    /// Gets the paragraphs in the order of <see cref="Text"/>. There is always at least one.
    /// </summary>
    public IReadOnlyList<PdfRichTextParagraph> Paragraphs { get; }

    /// <summary>
    /// Returns the text as one paragraph, in the style of the first one, with a space in place of each line break.
    /// </summary>
    internal PdfRichText JoinLines()
    {
        StringBuilder text = new(Text.Length);
        List<PdfRichTextStyle> styles = new(Text.Length);
        int index = 0;

        while (index < Text.Length)
        {
            int nextIndex = PdfTextCharacters.GetNextIndex(Text, index);
            bool isLineBreak = Text[index] is '\n' or '\r';
            string character = isLineBreak ? " " : Text.Substring(index, nextIndex - index);

            text.Append(character);
            styles.AddRange(Enumerable.Repeat(Styles[index], character.Length));
            index = nextIndex;
        }

        PdfRichTextParagraph[] paragraphs = [new PdfRichTextParagraph(text.Length, Paragraphs[0].Style)];

        return new PdfRichText(Source, HasMarkup, text.ToString(), styles, paragraphs);
    }
}
