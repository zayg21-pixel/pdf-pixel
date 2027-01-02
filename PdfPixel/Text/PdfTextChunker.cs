using PdfPixel.Geometry;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfPixel.Text;

/// <summary>
/// Groups a sequence of <see cref="PdfCharacter"/> instances into <see cref="PdfWord"/> tokens.
/// </summary>
public sealed class PdfTextChunker
{
    private const string Space = " ";
    private const char SoftHyphen = '­';

    /// <summary>
    /// The largest difference in radians between the angles of two characters on one line.
    /// </summary>
    private const float AngleTolerance = 0.01f;

    private readonly PdfValueList<char> _text = new();
    private readonly PdfValueList<int> _textOffsets = new();
    private readonly PdfValueList<PdfRectangle> _boundingBoxes = new();
    private readonly PdfValueList<float> _angles = new();
    private readonly List<PdfWord> _words = [];
    private bool _hasMultiUnitCharacter;
    private bool _hasAngle;
    private PdfWordType _wordType;
    private int _lineIndex;
    private int _partStart;
    private int _partIndex;
    private float _wordGapRatio;
    private float _lineOffsetRatio;

    /// <summary>
    /// Chunks a sequence of characters into the text of a page, its words in reading order.
    /// Quote and other punctuation is a separate word, but not an apostrophe between two letters. Whitespace is a <see cref="PdfWordType.Space"/> word, generated as a space
    /// between two words separated by a gap and as a line break at the end of a line when the characters have none.
    /// A word hyphenated at the end of a line continues on the next line in a word with the next <see cref="PdfWord.PartIndex"/>.
    /// A character whose angle differs from the previous one's starts a new line.
    /// </summary>
    /// <param name="characters">Characters in reading order.</param>
    /// <param name="properties">Properties providing the word gap and line offset ratios.</param>
    public PdfPageText ChunkCharacters(in ReadOnlySpan<PdfCharacter> characters, PdfTextExtractionProperties properties)
    {
        if (properties == null)
        {
            throw new ArgumentNullException(nameof(properties));
        }

        _wordGapRatio = properties.WordGapRatio;
        _lineOffsetRatio = properties.LineOffsetRatio;
        _text.Clear();
        _textOffsets.Clear();
        _boundingBoxes.Clear();
        _angles.Clear();
        _words.Clear();
        _hasMultiUnitCharacter = false;
        _hasAngle = false;
        _lineIndex = 0;
        _partStart = 0;
        _partIndex = 0;

        PdfRectangle? previousContentBox = null;
        float previousContentAngle = 0;
        var previousIsSpace = false;

        for (int index = 0; index < characters.Length; index++)
        {
            PdfCharacter character = characters[index];
            PdfWordType type = GetWordType(characters, index);

            if (type != PdfWordType.Space)
            {
                PdfRectangle box = character.BoundingBox;
                bool isNewLine = previousContentBox != null
                    && (!IsSameAngle(previousContentAngle, character.Angle) || IsNewLine(previousContentBox.Value, box));

                if (previousContentBox != null && isNewLine)
                {
                    PdfRectangle previousBox = previousContentBox.Value;
                    PdfRectangle lineBreakBox = new(previousBox.Right, previousBox.Top, previousBox.Right, previousBox.Bottom);

                    if (!previousIsSpace && IsHyphenation(character.Text))
                    {
                        AddCharacter(PdfTextCharacters.LineBreak, lineBreakBox, previousContentAngle);
                        FlushPart();
                    }
                    else
                    {
                        if (!previousIsSpace)
                        {
                            AddSeparator(PdfTextCharacters.LineBreak, lineBreakBox, previousContentAngle);
                        }

                        FlushWord();
                    }

                    _lineIndex++;
                }
                else if (previousContentBox != null && !previousIsSpace && IsWordGap(previousContentBox.Value, box))
                {
                    AddSeparator(Space, GetGapBox(previousContentBox.Value, box), character.Angle);
                }

                previousContentBox = box;
                previousContentAngle = character.Angle;
            }

            AppendCharacter(character.Text, character.BoundingBox, character.Angle, type);
            previousIsSpace = type == PdfWordType.Space;
        }

        FlushWord();

        int[]? textOffsets = null;

        if (_hasMultiUnitCharacter)
        {
            _textOffsets.Add(_text.Count);
            textOffsets = _textOffsets.Span.ToArray();
        }

        float[]? angles = null;

        if (_hasAngle)
        {
            angles = _angles.Span.ToArray();
        }

        return new PdfPageText(_text.Span.ToString(), _boundingBoxes.Span.ToArray(), angles, textOffsets, _words.ToArray());
    }

    private void AppendCharacter(string? text, in PdfRectangle boundingBox, float angle, PdfWordType type)
    {
        bool hasWord = _boundingBoxes.Count > _partStart || _partIndex > 0;

        if (hasWord && (type != _wordType || type == PdfWordType.Punctuation))
        {
            FlushWord();
        }

        _wordType = type;
        AddCharacter(text, boundingBox, angle);
    }

    private void AddSeparator(string text, in PdfRectangle boundingBox, float angle)
    {
        FlushWord();
        _wordType = PdfWordType.Space;
        AddCharacter(text, boundingBox, angle);
        FlushWord();
    }

    private void AddCharacter(string? text, in PdfRectangle boundingBox, float angle)
    {
        int textStart = _text.Count;

        _textOffsets.Add(textStart);
        _boundingBoxes.Add(boundingBox);
        _angles.Add(angle);

        if (angle != 0)
        {
            _hasAngle = true;
        }

        if (text != null)
        {
            foreach (char character in text)
            {
                _text.Add(character);
            }
        }

        if (_text.Count - textStart != 1)
        {
            _hasMultiUnitCharacter = true;
        }
    }

    private ReadOnlySpan<char> GetCharacterText(int characterIndex)
    {
        ReadOnlySpan<int> textOffsets = _textOffsets.Span;
        int textStart = textOffsets[characterIndex];
        int textEnd = _text.Count;

        if (characterIndex + 1 < textOffsets.Length)
        {
            textEnd = textOffsets[characterIndex + 1];
        }

        return _text.Span.Slice(textStart, textEnd - textStart);
    }

    /// <summary>
    /// Whether <paramref name="currentText"/>, the text of the first character of a new line, continues a word that ends
    /// in a letter and a hyphen on the previous line.
    /// </summary>
    private bool IsHyphenation(string? currentText)
    {
        int count = _boundingBoxes.Count;

        if (_wordType != PdfWordType.Normal || count - _partStart < 2 || currentText == null)
        {
            return false;
        }

        return IsHyphen(GetCharacterText(count - 1))
            && PdfTextCharacters.IsLetter(GetCharacterText(count - 2))
            && PdfTextCharacters.IsLetter(currentText.AsSpan());
    }

    private void FlushPart()
    {
        int count = _boundingBoxes.Count - _partStart;

        if (count == 0)
        {
            return;
        }

        _words.Add(new PdfWord(_wordType, _lineIndex, _partStart, count, _partIndex));
        _partStart = _boundingBoxes.Count;
        _partIndex++;
    }

    private void FlushWord()
    {
        FlushPart();
        _partIndex = 0;
    }

    /// <summary>
    /// Returns what the character at <paramref name="index"/> is part of, with its neighbors on the same line and not
    /// separated by a gap.
    /// </summary>
    private PdfWordType GetWordType(in ReadOnlySpan<PdfCharacter> characters, int index)
    {
        ReadOnlySpan<char> previousText = (index > 0 && IsAdjacent(characters[index - 1], characters[index]))
            ? characters[index - 1].Text.AsSpan()
            : default;

        ReadOnlySpan<char> nextText = (index + 1 < characters.Length && IsAdjacent(characters[index], characters[index + 1]))
            ? characters[index + 1].Text.AsSpan()
            : default;

        return PdfTextCharacters.GetWordType(characters[index].Text.AsSpan(), previousText, nextText);
    }

    private bool IsAdjacent(in PdfCharacter previousCharacter, in PdfCharacter character)
    {
        return IsSameAngle(previousCharacter.Angle, character.Angle)
            && !IsNewLine(previousCharacter.BoundingBox, character.BoundingBox)
            && !IsWordGap(previousCharacter.BoundingBox, character.BoundingBox);
    }

    /// <summary>
    /// Whether <paramref name="previousAngle"/> and <paramref name="currentAngle"/> differ by at most
    /// <see cref="AngleTolerance"/>, across the turn from π to -π included.
    /// </summary>
    private static bool IsSameAngle(float previousAngle, float currentAngle)
    {
        float difference = Math.Abs(currentAngle - previousAngle);

        return Math.Min(difference, (2 * MathF.PI) - difference) <= AngleTolerance;
    }

    private bool IsNewLine(in PdfRectangle previousBox, in PdfRectangle currentBox)
    {
        float height = Math.Max(previousBox.Height, currentBox.Height);

        return height > 0
            && Math.Abs(currentBox.MidY - previousBox.MidY) > height * _lineOffsetRatio;
    }

    private bool IsWordGap(in PdfRectangle previousBox, in PdfRectangle currentBox)
    {
        float height = Math.Max(previousBox.Height, currentBox.Height);

        return height > 0
            && (currentBox.Left - previousBox.Right > height * _wordGapRatio || currentBox.Right < previousBox.Left);
    }

    private static PdfRectangle GetGapBox(in PdfRectangle previousBox, in PdfRectangle currentBox)
    {
        return new(
            previousBox.Right,
            Math.Min(previousBox.Top, currentBox.Top),
            Math.Max(previousBox.Right, currentBox.Left),
            Math.Max(previousBox.Bottom, currentBox.Bottom));
    }

    private static bool IsHyphen(in ReadOnlySpan<char> text)
    {
        if (text.Length != 1)
        {
            return false;
        }

        return text[0] == SoftHyphen
            || char.GetUnicodeCategory(text[0]) == UnicodeCategory.DashPunctuation;
    }
}
