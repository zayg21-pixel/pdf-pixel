using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokenization;

internal static class PostScriptStringReader
{
    // Digits of four bytes.
    private const int Base85GroupLength = 5;

    /// <summary>
    /// Reads a string in parentheses. Returns null when it is not closed.
    /// </summary>
    public static byte[]? ReadLiteral(in ReadOnlySpan<byte> data, ref int position)
    {
        position++;
        List<byte> characters = [];
        int depth = 1;

        while (position < data.Length && depth > 0)
        {
            if (PostScriptCharacters.SkipLineEnd(data, ref position))
            {
                // Every end of line in a string is a line feed.
                characters.Add((byte)'\n');
                continue;
            }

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
    /// Reads a string in angle brackets. Returns null when it is not closed or has other characters than digits.
    /// </summary>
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
                uint? digit = PostScriptCharacters.GetHexadecimalValue(value);

                if (digit == null)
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
    /// Reads pairs of hexadecimal digits and skips everything between the digits, up to the end of the data
    /// or until the destination is full.
    /// </summary>
    /// <returns>The number of bytes written to the destination.</returns>
    public static int ReadHexadecimalDigits(in ReadOnlySpan<byte> data, ref int position, in Span<byte> destination)
    {
        uint? firstDigit = null;
        int count = 0;

        while (position < data.Length && count < destination.Length)
        {
            uint? digit = PostScriptCharacters.GetHexadecimalValue(data[position++]);

            if (digit != null)
            {
                if (firstDigit == null)
                {
                    firstDigit = digit;
                }
                else
                {
                    destination[count++] = (byte)((firstDigit.Value << 4) | digit.Value);
                    firstDigit = null;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Reads a base-85 string between &lt;~ and ~&gt;. Returns null when it is not closed or is malformed.
    /// </summary>
    public static byte[]? ReadBase85(in ReadOnlySpan<byte> data, ref int position)
    {
        position += 2;
        List<byte> characters = [];
        uint group = 0;
        int digitCount = 0;

        while (position < data.Length && data[position] != (byte)'~')
        {
            byte value = data[position];

            if (value == (byte)'z' && digitCount == 0)
            {
                AddGroup(characters, 0, Base85GroupLength - 1);
            }
            else if (!PostScriptCharacters.IsWhitespace(value))
            {
                uint? extendedGroup = AppendBase85Digit(group, value);

                if (extendedGroup == null)
                {
                    return null;
                }

                group = extendedGroup.Value;
                digitCount++;

                if (digitCount == Base85GroupLength)
                {
                    AddGroup(characters, group, Base85GroupLength - 1);
                    group = 0;
                    digitCount = 0;
                }
            }

            position++;
        }

        // One digit is not enough for a byte.
        if (position + 1 >= data.Length || data[position + 1] != (byte)'>' || digitCount == 1)
        {
            return null;
        }

        position += 2;

        if (digitCount > 0)
        {
            // The last group has one byte less than digits. The missing digits are the highest ones, so the bytes are not rounded down.
            for (int i = digitCount; i < Base85GroupLength; i++)
            {
                uint? extendedGroup = AppendBase85Digit(group, (byte)'u');

                if (extendedGroup == null)
                {
                    return null;
                }

                group = extendedGroup.Value;
            }

            AddGroup(characters, group, digitCount - 1);
        }

        return characters.ToArray();
    }

    /// <summary>
    /// Returns the value of a group with one more digit. Returns null when it is not a digit or does not fit into four bytes.
    /// </summary>
    private static uint? AppendBase85Digit(uint group, byte character)
    {
        if (character < (byte)'!' || character > (byte)'u')
        {
            return null;
        }

        var digit = (uint)(character - '!');

        return (group > (uint.MaxValue - digit) / 85) ? null : (group * 85) + digit;
    }

    private static void AddGroup(List<byte> characters, uint group, int byteCount)
    {
        for (int i = 0; i < byteCount; i++)
        {
            characters.Add((byte)(group >> (24 - (8 * i))));
        }
    }

    private static void ReadEscapeSequence(in ReadOnlySpan<byte> data, ref int position, List<byte> characters)
    {
        // The string continues on the next line.
        if (position >= data.Length || PostScriptCharacters.SkipLineEnd(data, ref position))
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
}
