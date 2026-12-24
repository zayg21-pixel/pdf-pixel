using System;
using System.Text;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Character classes of the PostScript syntax.
/// </summary>
internal static class PostScriptCharacters
{
    /// <summary>
    /// Returns whether a character is white space.
    /// </summary>
    /// <param name="value">The character.</param>
    /// <returns>True for white space.</returns>
    public static bool IsWhitespace(byte value)
        => value == 0x20 || value == 0x09 || value == 0x0D || value == 0x0A || value == 0x0C || value == 0x00;

    /// <summary>
    /// Returns whether a character ends a name or a number.
    /// </summary>
    /// <param name="value">The character.</param>
    /// <returns>True for white space and delimiters.</returns>
    public static bool IsTokenTerminator(byte value)
    {
        switch ((char)value)
        {
            case '%':
            case '/':
            case '(':
            case ')':
            case '{':
            case '}':
            case '[':
            case ']':
            case '<':
            case '>':
            {
                return true;
            }
            default:
            {
                return IsWhitespace(value);
            }
        }
    }

    /// <summary>
    /// Returns the value of a digit in a radix up to 36.
    /// </summary>
    /// <param name="character">A decimal digit or a letter.</param>
    /// <returns>The value; null for any other character.</returns>
    public static uint? GetDigitValue(char character)
    {
        if (character >= '0' && character <= '9')
        {
            return (uint)(character - '0');
        }

        if (character >= 'A' && character <= 'Z')
        {
            return (uint)(character - 'A' + 10);
        }

        if (character >= 'a' && character <= 'z')
        {
            return (uint)(character - 'a' + 10);
        }

        return null;
    }

    /// <summary>
    /// Moves a position past white space and comments.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="position">The position to move.</param>
    public static void SkipWhitespace(in ReadOnlySpan<byte> data, ref int position)
    {
        var isComment = false;

        while (position < data.Length)
        {
            byte value = data[position];

            if (isComment)
            {
                isComment = value != (byte)'\n' && value != (byte)'\r';
            }
            else if (value == (byte)'%')
            {
                isComment = true;
            }
            else if (!IsWhitespace(value))
            {
                return;
            }

            position++;
        }
    }

    /// <summary>
    /// Returns the end of the name or number that starts at a position.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="start">The position of its first character.</param>
    /// <returns>The position after its last character.</returns>
    public static int FindTokenEnd(in ReadOnlySpan<byte> data, int start)
    {
        int end = start;
        while (end < data.Length && !IsTokenTerminator(data[end]))
        {
            end++;
        }

        return end;
    }

    /// <summary>
    /// Reads the characters up to the next white space or delimiter.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="position">The position to read from, moved past the text.</param>
    /// <returns>The text, empty when there is none.</returns>
    public static string ReadText(in ReadOnlySpan<byte> data, ref int position)
    {
        int start = position;
        position = FindTokenEnd(data, start);
        ReadOnlySpan<byte> text = data.Slice(start, position - start);

#if NETSTANDARD2_0
        return Encoding.ASCII.GetString(text.ToArray());
#else
        return Encoding.ASCII.GetString(text);
#endif
    }
}
