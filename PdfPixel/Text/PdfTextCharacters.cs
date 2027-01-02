using PdfPixel.Objects;
using System;
using System.Globalization;
using System.Text;

namespace PdfPixel.Text;

/// <summary>
/// What counts as one character or one line break in a text, which can take several places in its string, and as a word.
/// </summary>
public static class PdfTextCharacters
{
    /// <summary>
    /// Line break to put into a text. A text can also have others, which <see cref="SplitLines"/> finds.
    /// </summary>
    public const string LineBreak = "\n";

    private const string Space = " ";
    private const char Apostrophe = '\'';
    private const char TypographicApostrophe = '\u2019';

    private static readonly string[] LineBreaks = ["\r\n", "\r", LineBreak];

    /// <summary>
    /// Returns the index after the character or the line break at <paramref name="index"/>, or the end of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index in the text.</param>
    public static int GetNextIndex(string text, int index)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        int start = Math.Max(index, 0);

        return (start < text.Length) ? start + GetLength(text, start) : text.Length;
    }

    /// <summary>
    /// Returns the index of the character or the line break before <paramref name="index"/>, or the start of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index in the text.</param>
    public static int GetPreviousIndex(string text, int index)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        int previousIndex = Math.Max(Math.Min(index, text.Length) - 1, 0);

        return (IsInside(text, previousIndex)) ? previousIndex - 1 : previousIndex;
    }

    /// <summary>
    /// Returns whether <paramref name="index"/> is inside a character or a line break rather than before or after one.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index in the text.</param>
    public static bool IsInside(string text, int index)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        return index > 0 && index < text.Length && GetLength(text, index - 1) > 1;
    }

    /// <summary>
    /// Returns how many characters and line breaks <paramref name="text"/> has.
    /// </summary>
    /// <param name="text">The text.</param>
    public static int Count(string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        int count = 0;

        for (int index = 0; index < text.Length; index = GetNextIndex(text, index))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// Returns the first <paramref name="count"/> characters and line breaks of <paramref name="text"/>, or all when it has
    /// fewer.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="count">The number of characters; a negative one counts as 0.</param>
    public static string Take(string text, int count)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        int length = 0;

        for (int taken = 0; taken < count && length < text.Length; taken++)
        {
            length = GetNextIndex(text, length);
        }

        return text.Substring(0, length);
    }

    /// <summary>
    /// Returns the parts of <paramref name="text"/> between the line breaks.
    /// </summary>
    /// <param name="text">The text.</param>
    public static string[] SplitLines(string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        return text.Split(LineBreaks, StringSplitOptions.None);
    }

    /// <summary>
    /// Returns <paramref name="text"/> with a space in place of each line break.
    /// </summary>
    /// <param name="text">The text.</param>
    public static string JoinLines(string text) => string.Join(Space, SplitLines(text));

    /// <summary>
    /// Returns <paramref name="text"/> with spaces in place of tabs, and without other control characters, line breaks
    /// included.
    /// </summary>
    /// <param name="text">The text.</param>
    public static string RemoveControlCharacters(string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        StringBuilder builder = new(text.Length);

        foreach (char character in text)
        {
            if (character == '\t')
            {
                builder.Append(' ');
            }
            else if (!char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Returns the start of the word, the punctuation mark or the whitespace the character at <paramref name="index"/> belongs
    /// to.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of a character or a line break in the text.</param>
    public static int GetWordStart(string text, int index)
    {
        ValidateCharacterIndex(text, index);

        PdfWordType type = GetWordType(text, index);
        int start = index;

        while (start > 0 && type != PdfWordType.Punctuation)
        {
            int previousIndex = GetPreviousIndex(text, start);

            if (GetWordType(text, previousIndex) != type)
            {
                break;
            }

            start = previousIndex;
        }

        return start;
    }

    /// <summary>
    /// Returns the end of the word, the punctuation mark or the whitespace the character at <paramref name="index"/> belongs
    /// to.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of a character or a line break in the text.</param>
    public static int GetWordEnd(string text, int index)
    {
        ValidateCharacterIndex(text, index);

        PdfWordType type = GetWordType(text, index);
        int end = GetNextIndex(text, index);

        while (end < text.Length && type != PdfWordType.Punctuation && GetWordType(text, end) == type)
        {
            end = GetNextIndex(text, end);
        }

        return end;
    }

    /// <summary>
    /// Returns the start of the next word or punctuation mark after <paramref name="index"/>, or the end of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index in the text.</param>
    public static int GetNextWordIndex(string text, int index)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        int nextIndex = Math.Max(index, 0);

        if (nextIndex < text.Length && GetWordType(text, nextIndex) != PdfWordType.Space)
        {
            nextIndex = GetWordEnd(text, nextIndex);
        }

        if (nextIndex < text.Length && GetWordType(text, nextIndex) == PdfWordType.Space)
        {
            nextIndex = GetWordEnd(text, nextIndex);
        }

        return Math.Min(nextIndex, text.Length);
    }

    /// <summary>
    /// Returns the start of the word or punctuation mark before <paramref name="index"/>, or the start of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index in the text.</param>
    public static int GetPreviousWordIndex(string text, int index)
    {
        int previousIndex = GetPreviousIndex(text, index);

        if (text.Length == 0)
        {
            return 0;
        }

        if (GetWordType(text, previousIndex) == PdfWordType.Space)
        {
            previousIndex = GetPreviousIndex(text, GetWordStart(text, previousIndex));
        }

        return GetWordStart(text, previousIndex);
    }

    /// <summary>
    /// Returns what the character <paramref name="text"/> is part of. An apostrophe between two letters belongs to their word.
    /// </summary>
    /// <param name="text">The text of the character.</param>
    /// <param name="previousText">The text of the character right before it, or an empty one.</param>
    /// <param name="nextText">The text of the character right after it, or an empty one.</param>
    internal static PdfWordType GetWordType(in ReadOnlySpan<char> text, in ReadOnlySpan<char> previousText, in ReadOnlySpan<char> nextText)
    {
        if (text.Length == 0)
        {
            return PdfWordType.Normal;
        }

        if (IsWhiteSpace(text))
        {
            return PdfWordType.Space;
        }

        if (!IsPunctuation(text[0]) || (IsApostrophe(text) && IsLetter(previousText) && IsLetter(nextText)))
        {
            return PdfWordType.Normal;
        }

        return PdfWordType.Punctuation;
    }

    /// <summary>
    /// Returns whether <paramref name="text"/> starts with a letter.
    /// </summary>
    internal static bool IsLetter(in ReadOnlySpan<char> text) => text.Length > 0 && char.IsLetter(text[0]);

    /// <summary>
    /// Returns how many places <paramref name="codePoint"/> takes in a string.
    /// </summary>
    internal static int GetLength(uint codePoint) => (codePoint > char.MaxValue) ? 2 : 1;

    private static PdfWordType GetWordType(string text, int index)
    {
        int previousIndex = GetPreviousIndex(text, index);
        int nextIndex = GetNextIndex(text, index);

        return GetWordType(
            text.AsSpan(index, nextIndex - index),
            text.AsSpan(previousIndex, index - previousIndex),
            text.AsSpan(nextIndex, GetNextIndex(text, nextIndex) - nextIndex));
    }

    private static bool IsWhiteSpace(in ReadOnlySpan<char> text)
    {
        foreach (char character in text)
        {
            if (!char.IsWhiteSpace(character))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPunctuation(char character)
    {
        UnicodeCategory category = char.GetUnicodeCategory(character);

        return category == UnicodeCategory.InitialQuotePunctuation
            || category == UnicodeCategory.FinalQuotePunctuation
            || category == UnicodeCategory.OtherPunctuation;
    }

    private static bool IsApostrophe(in ReadOnlySpan<char> text) => text.Length == 1 && (text[0] == Apostrophe || text[0] == TypographicApostrophe);

    private static void ValidateCharacterIndex(string text, int index)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (index < 0 || index >= text.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static int GetLength(string text, int index)
    {
        if (text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
        {
            return 2;
        }

        _ = text.GetCodePoint(index, out int length);

        return length;
    }
}
