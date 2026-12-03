using System;

namespace PdfPixel.Text;

/// <summary>
/// Represents a word extracted from a PDF page on one text line: its type and the range of its characters among the
/// characters of the <see cref="PdfPageText"/> it belongs to.
/// </summary>
public readonly struct PdfWord
{
    /// <summary>
    /// Initializes a new <see cref="PdfWord"/> of the given type over <paramref name="characterCount"/> characters of the page
    /// from <paramref name="startIndex"/>, on one text line.
    /// </summary>
    public PdfWord(PdfWordType type, int lineIndex, int startIndex, int characterCount, int partIndex)
    {
        if (characterCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(characterCount), "A word has at least one character.");
        }

        Type = type;
        LineIndex = lineIndex;
        StartIndex = startIndex;
        CharacterCount = characterCount;
        PartIndex = partIndex;
    }

    /// <summary>
    /// Whether this token is a normal word, a punctuation mark or whitespace.
    /// </summary>
    public PdfWordType Type { get; }

    /// <summary>
    /// Zero-based index of the text line this word is on.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>
    /// Index of the first character of this word among the characters of the page.
    /// </summary>
    public int StartIndex { get; }

    /// <summary>
    /// Number of characters of this word.
    /// </summary>
    public int CharacterCount { get; }

    /// <summary>
    /// Zero-based index of this word among the parts of a word hyphenated across lines, zero for a word on one line.
    /// A word continued by the next word ends with the hyphen and a generated line break.
    /// </summary>
    public int PartIndex { get; }
}
