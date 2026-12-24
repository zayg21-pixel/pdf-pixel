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

    public static uint? GetHexadecimalValue(byte value)
    {
        uint? digit = GetDigitValue((char)value);
        return (digit < 16) ? digit : null;
    }

    /// <summary>
    /// Skips white space and comments.
    /// </summary>
    public static void SkipWhitespace(in ReadOnlySpan<byte> data, ref int position)
    {
        while (position < data.Length && (IsWhitespace(data[position]) || data[position] == (byte)'%'))
        {
            position = (data[position] == (byte)'%') ? FindLineEnd(data, position) : position + 1;
        }
    }

    /// <summary>
    /// Skips one white space character or end of line, if there is one.
    /// </summary>
    public static void SkipSeparator(in ReadOnlySpan<byte> data, ref int position)
    {
        if (!SkipLineEnd(data, ref position) && position < data.Length && IsWhitespace(data[position]))
        {
            position++;
        }
    }

    /// <summary>
    /// Skips one end of line, if there is one: a carriage return, a line feed, or both in this order.
    /// </summary>
    /// <returns>True when there was one.</returns>
    public static bool SkipLineEnd(in ReadOnlySpan<byte> data, ref int position)
    {
        int start = position;

        if (position < data.Length && data[position] == (byte)'\r')
        {
            position++;
        }

        if (position < data.Length && data[position] == (byte)'\n')
        {
            position++;
        }

        return position > start;
    }

    /// <summary>
    /// Returns the position of the next end of line, or the end of the data when there is none.
    /// </summary>
    public static int FindLineEnd(in ReadOnlySpan<byte> data, int start)
    {
        int length = data.Slice(start).IndexOfAny((byte)'\r', (byte)'\n');
        return (length >= 0) ? start + length : data.Length;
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
