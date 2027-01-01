using PdfPixel.Objects;
using System;
using System.Text;

namespace PdfPixel.Text;

/// <summary>
/// What counts as one character or one line break in a text, which can take several places in its string.
/// </summary>
public static class PdfTextCharacters
{
    /// <summary>
    /// Line break to put into a text. A text can also have others, which <see cref="SplitLines"/> finds.
    /// </summary>
    public const string LineBreak = "\n";

    private const string Space = " ";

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
    /// Returns how many places <paramref name="codePoint"/> takes in a string.
    /// </summary>
    internal static int GetLength(uint codePoint) => (codePoint > char.MaxValue) ? 2 : 1;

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
