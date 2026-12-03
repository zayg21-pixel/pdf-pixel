using PdfPixel.Geometry;
using System;

namespace PdfPixel.Text;

/// <summary>
/// The text of a PDF page in reading order: the text of its characters, their bounding boxes, and the words grouping
/// them, each word a range of the characters.
/// </summary>
public sealed class PdfPageText
{
    private readonly PdfRectangle[] _boundingBoxes;
    private readonly int[]? _textOffsets;
    private readonly PdfWord[] _words;

    /// <summary>
    /// Initializes the text of a page from the text of its characters, their bounding boxes, the start of each
    /// character in the text followed by the length of the text (<see langword="null"/> when every character is one
    /// UTF-16 unit), and the words over the characters.
    /// </summary>
    internal PdfPageText(string text, PdfRectangle[] boundingBoxes, int[]? textOffsets, PdfWord[] words)
    {
        Text = text;
        _boundingBoxes = boundingBoxes;
        _textOffsets = textOffsets;
        _words = words;
    }

    /// <summary>
    /// The text of the page's characters in reading order, the spaces and line breaks between words included.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// The number of characters of the page.
    /// </summary>
    public int CharacterCount => _boundingBoxes.Length;

    /// <summary>
    /// The bounding box of each character of the page in page coordinates, in reading order.
    /// </summary>
    public ReadOnlySpan<PdfRectangle> BoundingBoxes => _boundingBoxes;

    /// <summary>
    /// The words of the page in reading order, whitespace and punctuation as words of their own.
    /// </summary>
    public ReadOnlySpan<PdfWord> Words => _words;

    /// <summary>
    /// Returns the position in <see cref="Text"/> where the character at <paramref name="characterIndex"/> starts,
    /// the length of <see cref="Text"/> for <see cref="CharacterCount"/>.
    /// </summary>
    public int GetTextIndex(int characterIndex)
    {
        if (characterIndex < 0 || characterIndex > CharacterCount)
        {
            throw new ArgumentOutOfRangeException(nameof(characterIndex));
        }

        if (_textOffsets == null)
        {
            return characterIndex;
        }

        return _textOffsets[characterIndex];
    }

    /// <summary>
    /// Returns the text of <paramref name="characterCount"/> characters starting at <paramref name="startIndex"/>.
    /// </summary>
    public ReadOnlySpan<char> GetCharacterText(int startIndex, int characterCount)
    {
        int textStart = GetTextIndex(startIndex);
        int textEnd = GetTextIndex(startIndex + characterCount);

        return Text.AsSpan(textStart, textEnd - textStart);
    }

    /// <summary>
    /// Returns the text of <paramref name="word"/>.
    /// </summary>
    public ReadOnlySpan<char> GetWordText(in PdfWord word) => GetCharacterText(word.StartIndex, word.CharacterCount);

    /// <summary>
    /// Returns the bounding boxes of the characters of <paramref name="word"/>.
    /// </summary>
    public ReadOnlySpan<PdfRectangle> GetWordBoundingBoxes(in PdfWord word) => _boundingBoxes.AsSpan(word.StartIndex, word.CharacterCount);

    /// <summary>
    /// Returns the bounding box of <paramref name="word"/> in page coordinates: the union of its characters' bounding boxes.
    /// </summary>
    public PdfRectangle GetBoundingBox(in PdfWord word)
    {
        ReadOnlySpan<PdfRectangle> boundingBoxes = GetWordBoundingBoxes(word);
        PdfRectangle boundingBox = boundingBoxes[0];

        for (int index = 1; index < boundingBoxes.Length; index++)
        {
            boundingBox = PdfRectangle.Union(boundingBox, boundingBoxes[index]);
        }

        return boundingBox;
    }
}
