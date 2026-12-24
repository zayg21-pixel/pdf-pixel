using System;
using System.Text;

namespace PdfPixel.PostScript.Tokenization;

internal static class PostScriptCharacters
{
    public static bool IsWhitespace(byte value)
        => value == 0x20 || value == 0x09 || value == 0x0D || value == 0x0A || value == 0x0C || value == 0x00;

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
    /// Skips white space and comments.
    /// </summary>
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
    /// Skips one white space character, if there is one.
    /// </summary>
    public static void SkipSeparator(in ReadOnlySpan<byte> data, ref int position)
    {
        if (position < data.Length && IsWhitespace(data[position]))
        {
            position++;
        }
    }

    public static int FindTokenEnd(in ReadOnlySpan<byte> data, int start)
    {
        int end = start;
        while (end < data.Length && !IsTokenTerminator(data[end]))
        {
            end++;
        }

        return end;
    }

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
