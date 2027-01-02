using PdfPixel.Geometry;
using System;

namespace PdfPixel.Text;

/// <summary>
/// The text of a PDF page in reading order: the text of its characters, their bounding boxes and angles, and the words
/// grouping them, each word a range of the characters.
/// </summary>
public sealed class PdfPageText
{
    private readonly PdfRectangle[] _boundingBoxes;
    private readonly float[]? _angles;
    private readonly int[]? _textOffsets;
    private readonly PdfWord[] _words;

    /// <summary>
    /// Initializes the text of a page from the text of its characters, their bounding boxes, their angles
    /// (<see langword="null"/> when every angle is zero), the start of each character in the text followed by the length
    /// of the text (<see langword="null"/> when every character is one UTF-16 unit), and the words over the characters.
    /// </summary>
    internal PdfPageText(string text, PdfRectangle[] boundingBoxes, float[]? angles, int[]? textOffsets, PdfWord[] words)
    {
        Text = text;
        _boundingBoxes = boundingBoxes;
        _angles = angles;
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
    /// The bounding box of each character of the page in its upright frame, page coordinates rotated by its angle
    /// backwards (<see cref="PdfCharacter.BoundingBox"/>), in reading order.
    /// </summary>
    public ReadOnlySpan<PdfRectangle> BoundingBoxes => _boundingBoxes;

    /// <summary>
    /// Returns the angle in radians of the baseline of the character at <paramref name="characterIndex"/> in page
    /// coordinates (<see cref="PdfCharacter.Angle"/>).
    /// </summary>
    public float GetAngle(int characterIndex)
    {
        if (characterIndex < 0 || characterIndex >= CharacterCount)
        {
            throw new ArgumentOutOfRangeException(nameof(characterIndex));
        }

        if (_angles == null)
        {
            return 0;
        }

        return _angles[characterIndex];
    }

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
    /// Returns the index of the first character of the word the character at <paramref name="characterIndex"/> belongs to. A
    /// word hyphenated across lines counts as one.
    /// </summary>
    public int GetWordStart(int characterIndex)
    {
        int wordIndex = FindWord(characterIndex);

        while (_words[wordIndex].PartIndex > 0)
        {
            wordIndex--;
        }

        return _words[wordIndex].StartIndex;
    }

    /// <summary>
    /// Returns the index after the last character of the word the character at <paramref name="characterIndex"/> belongs to. A
    /// word hyphenated across lines counts as one.
    /// </summary>
    public int GetWordEnd(int characterIndex)
    {
        int wordIndex = FindWord(characterIndex);

        while (wordIndex + 1 < _words.Length && _words[wordIndex + 1].PartIndex > 0)
        {
            wordIndex++;
        }

        return _words[wordIndex].StartIndex + _words[wordIndex].CharacterCount;
    }

    /// <summary>
    /// Returns the index of the first character of the next word or punctuation mark after <paramref name="characterIndex"/>,
    /// or <see cref="CharacterCount"/> when there is none.
    /// </summary>
    public int GetNextWordIndex(int characterIndex)
    {
        int nextIndex = Math.Max(characterIndex, 0);

        if (nextIndex < CharacterCount && !IsSpace(nextIndex))
        {
            nextIndex = GetWordEnd(nextIndex);
        }

        while (nextIndex < CharacterCount && IsSpace(nextIndex))
        {
            nextIndex = GetWordEnd(nextIndex);
        }

        return Math.Min(nextIndex, CharacterCount);
    }

    /// <summary>
    /// Returns the index of the first character of the word or punctuation mark before <paramref name="characterIndex"/>, or 0
    /// when there is none.
    /// </summary>
    public int GetPreviousWordIndex(int characterIndex)
    {
        int previousIndex = Math.Min(characterIndex, CharacterCount);

        while (previousIndex > 0 && IsSpace(previousIndex - 1))
        {
            previousIndex = GetWordStart(previousIndex - 1);
        }

        return (previousIndex > 0) ? GetWordStart(previousIndex - 1) : 0;
    }

    /// <summary>
    /// Returns the area the character at <paramref name="characterIndex"/> covers in page coordinates: its bounding box
    /// rotated by its angle, bounded along the page axes.
    /// </summary>
    public PdfRectangle GetPageBoundingBox(int characterIndex)
        => PdfMatrix.CreateRotation(GetAngle(characterIndex)).MapRect(_boundingBoxes[characterIndex]);

    /// <summary>
    /// Returns the bounding box of <paramref name="word"/> in the upright frame its characters share: the union of
    /// their bounding boxes.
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

    private bool IsSpace(int characterIndex) => _words[FindWord(characterIndex)].Type == PdfWordType.Space;

    /// <summary>
    /// Returns the index of the word the character at <paramref name="characterIndex"/> is in. Every character is in one.
    /// </summary>
    private int FindWord(int characterIndex)
    {
        if (characterIndex < 0 || characterIndex >= CharacterCount)
        {
            throw new ArgumentOutOfRangeException(nameof(characterIndex));
        }

        int first = 0;
        int last = _words.Length - 1;

        while (first < last)
        {
            int middle = (first + last + 1) / 2;

            if (_words[middle].StartIndex <= characterIndex)
            {
                first = middle;
            }
            else
            {
                last = middle - 1;
            }
        }

        return first;
    }
}
