using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Reads strings in parentheses and in angle brackets.
/// </summary>
internal static class PostScriptStringReader
{
    /// <summary>
    /// Reads a string in parentheses.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="position">The position of the opening parenthesis, moved past the string.</param>
    /// <returns>The characters; null when the string is not closed.</returns>
    public static byte[]? ReadLiteral(in ReadOnlySpan<byte> data, ref int position)
    {
        position++;
        List<byte> characters = [];
        int depth = 1;

        while (position < data.Length && depth > 0)
        {
            byte value = data[position++];

            switch ((char)value)
            {
                case '(':
                {
                    depth++;
                    characters.Add(value);
                    break;
                }
                case ')':
                {
                    depth--;
                    if (depth > 0)
                    {
                        characters.Add(value);
                    }

                    break;
                }
                case '\\':
                {
                    ReadEscapeSequence(data, ref position, characters);
                    break;
                }
                case '\r':
                {
                    // Every end of line in a string is a line feed.
                    SkipLineFeed(data, ref position);
                    characters.Add((byte)'\n');
                    break;
                }
                default:
                {
                    characters.Add(value);
                    break;
                }
            }
        }

        return (depth == 0) ? characters.ToArray() : null;
    }

    /// <summary>
    /// Reads a string of hexadecimal digits in angle brackets.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="position">The position of the opening bracket, moved past the string.</param>
    /// <returns>The characters; null when the string is not closed or has other characters than digits.</returns>
    public static byte[]? ReadHexadecimal(in ReadOnlySpan<byte> data, ref int position)
    {
        position++;
        List<byte> characters = [];
        uint? firstDigit = null;

        while (position < data.Length && data[position] != (byte)'>')
        {
            byte value = data[position];

            if (!PostScriptCharacters.IsWhitespace(value))
            {
                uint? digit = PostScriptCharacters.GetDigitValue((char)value);

                if (digit == null || digit.Value > 0xF)
                {
                    return null;
                }

                if (firstDigit == null)
                {
                    firstDigit = digit;
                }
                else
                {
                    characters.Add((byte)((firstDigit.Value << 4) | digit.Value));
                    firstDigit = null;
                }
            }

            position++;
        }

        if (position == data.Length)
        {
            return null;
        }

        position++;

        if (firstDigit != null)
        {
            // A missing last digit is 0.
            characters.Add((byte)(firstDigit.Value << 4));
        }

        return characters.ToArray();
    }

    /// <summary>
    /// Reads what follows a backslash and adds the character it stands for, if any.
    /// </summary>
    private static void ReadEscapeSequence(in ReadOnlySpan<byte> data, ref int position, List<byte> characters)
    {
        if (position >= data.Length)
        {
            return;
        }

        byte escaped = data[position++];

        switch ((char)escaped)
        {
            case 'n':
            {
                characters.Add((byte)'\n');
                break;
            }
            case 'r':
            {
                characters.Add((byte)'\r');
                break;
            }
            case 't':
            {
                characters.Add((byte)'\t');
                break;
            }
            case 'b':
            {
                characters.Add((byte)'\b');
                break;
            }
            case 'f':
            {
                characters.Add((byte)'\f');
                break;
            }
            case '\n':
            {
                // The string continues on the next line.
                break;
            }
            case '\r':
            {
                SkipLineFeed(data, ref position);
                break;
            }
            default:
            {
                if (!IsOctalDigit(escaped))
                {
                    // The backslash is ignored.
                    characters.Add(escaped);
                    break;
                }

                int value = escaped - '0';
                int end = Math.Min(position + 2, data.Length);

                while (position < end && IsOctalDigit(data[position]))
                {
                    value = (value * 8) + data[position] - '0';
                    position++;
                }

                characters.Add(unchecked((byte)value));
                break;
            }
        }
    }

    private static bool IsOctalDigit(byte value) => value >= '0' && value <= '7';

    private static void SkipLineFeed(in ReadOnlySpan<byte> data, ref int position)
    {
        if (position < data.Length && data[position] == '\n')
        {
            position++;
        }
    }
}
