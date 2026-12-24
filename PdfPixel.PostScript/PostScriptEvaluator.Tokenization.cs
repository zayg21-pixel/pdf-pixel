using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PdfPixel.PostScript;

/// <summary>
/// Tokenization helpers for PostScriptExpressionEvaluator (split for clarity).
/// Single-pass scanner building nested procedures using a stack.
/// Span-based to allow binary-safe parsing for Type1 font streams.
/// </summary>
public partial class PostScriptEvaluator
{
    /// <summary>
    /// Tells how far the program is read.
    /// </summary>
    private enum TokenizationStatus
    {
        /// <summary>
        /// The next token is read.
        /// </summary>
        Reading,

        /// <summary>
        /// The whole program is read.
        /// </summary>
        Completed,

        /// <summary>
        /// An error ended the reading.
        /// </summary>
        Error
    }

    private List<PostScriptToken> Tokenize(in ReadOnlySpan<byte> data)
    {
        List<PostScriptToken> result = [];

        // The index in the result where the contents of each open procedure start.
        Stack<int> procedureStarts = [];
        int position = 0;
        int length = data.Length;

        while (position < length && _tokenizationStatus == TokenizationStatus.Reading)
        {
            SkipWhitespace(data, ref position);
            if (position >= length)
            {
                break;
            }

            byte b = data[position];
            var c = (char)b; // Structural ASCII only.

            switch (c)
            {
                case '{':
                {
                    position++;
                    procedureStarts.Push(result.Count);
                    continue;
                }
                case '}':
                {
                    position++;
                    if (procedureStarts.Count == 0)
                    {
                        FailTokenization("syntaxerror: closing brace without an opening one");
                        continue;
                    }

                    int startIndex = procedureStarts.Pop();
                    int count = result.Count - startIndex;
                    var innerTokens = new PostScriptToken[count];

                    result.CopyTo(startIndex, innerTokens, 0, count);
                    result.RemoveRange(startIndex, count);
                    result.Add(new PostScriptProcedure(innerTokens));
                    continue;
                }
                case '[':
                case ']':
                {
                    position++;
                    result.Add(new PostScriptExecutableName((c == '[') ? "[" : "]"));
                    continue;
                }
                case '>':
                {
                    position++;
                    if (position < length && data[position] == (byte)'>')
                    {
                        position++;
                        result.Add(new PostScriptExecutableName(">>"));
                        continue;
                    }
                    else
                    {
                        _logger.LogWarning("Unexpected single '>' character in PostScript data.");
                        continue;
                    }
                }
                case '(':
                {
                    byte[]? text = ReadLiteralString(data, ref position);
                    if (text == null)
                    {
                        FailTokenization("syntaxerror: string without a closing parenthesis");
                        continue;
                    }

                    result.Add(new PostScriptString(text));
                    continue;
                }
                case '<':
                {
                    if (position + 1 < length && data[position + 1] == (byte)'<')
                    {
                        position += 2;
                        result.Add(new PostScriptExecutableName("<<"));
                        continue;
                    }
                    else
                    {
                        byte[]? hex = ReadHexString(data, ref position);
                        if (hex == null)
                        {
                            FailTokenization("syntaxerror: invalid hexadecimal string");
                            continue;
                        }

                        result.Add(new PostScriptString(hex));
                        continue;
                    }
                }
                case '/':
                {
                    position++;
                    int startName = position;
                    while (position < length && !IsTokenTerminator(data[position]))
                    {
                        position++;
                    }

                    string name = GetAsciiText(data.Slice(startName, position - startName));
                    result.Add(new PostScriptLiteralName(name));
                    continue;
                }
                default:
                {
                    int tokenStart = position;
                    while (position < length && !IsTokenTerminator(data[position]))
                    {
                        position++;
                    }

                    int tokenLength = position - tokenStart;
                    if (tokenLength <= 0)
                    {
                        position++;
                        continue;
                    }

                    string raw = GetAsciiText(data.Slice(tokenStart, tokenLength));

                    // Binary block gate detection (RD / -|).
                    if (raw == "RD" || raw == "-|")
                    {
                        // Must have preceding length number token.
                        if (result.Count == 0 || result[result.Count - 1] is not PostScriptInteger lenToken)
                        {
                            _logger.LogWarning("Binary block operator '{Operator}' encountered without preceding length number.", raw);
                            continue;
                        }

                        int byteCount = lenToken.IntegerValue;
                        if (byteCount < 0 || byteCount > length - position)
                        {
                            _logger.LogWarning("Binary block length out of range: {ByteCount}", byteCount);
                            continue;
                        }

                        // Consume exactly one whitespace delimiter (spec) if present at current position.
                        if (position < length && IsPsWhitespace(data[position]))
                        {
                            position++;
                        }

                        if (position + byteCount > length)
                        {
                            _logger.LogWarning("Insufficient data for binary block length {ByteCount}", byteCount);
                            continue;
                        }

                        var block = new byte[byteCount];
                        data.Slice(position, byteCount).CopyTo(block);
                        position += byteCount;
                        result[result.Count - 1] = new PostScriptBinaryString(block); // Replace length with binary data.

                        ResynchronizeBinaryBlock(data, ref position, result);
                        continue;
                    }

                    PostScriptNumber? number = ParseNumber(raw);

                    if (number != null)
                    {
                        result.Add(number);
                    }
                    else if (IsNumberTooLarge(raw))
                    {
                        FailTokenization("limitcheck: number too large: " + raw);
                    }
                    else
                    {
                        result.Add(new PostScriptExecutableName(raw));
                    }

                    continue;
                }
            }
        }

        if (procedureStarts.Count > 0)
        {
            // An error before the end of the data is the reason why the procedure is not closed.
            if (_tokenizationStatus == TokenizationStatus.Reading)
            {
                FailTokenization("syntaxerror: procedure without a closing brace");
            }

            // A procedure is an object only once it is closed.
            int outermostStart = procedureStarts.Last();
            result.RemoveRange(outermostStart, result.Count - outermostStart);
        }

        if (_tokenizationStatus == TokenizationStatus.Error)
        {
            _logger.LogWarning("PostScript is read only up to an error at byte {Position}: {Error}", position, _tokenizationMessage);
        }
        else
        {
            _tokenizationStatus = TokenizationStatus.Completed;
        }

        return result;
    }

    private void FailTokenization(string message)
    {
        _tokenizationStatus = TokenizationStatus.Error;
        _tokenizationMessage = message;
    }

    private static string GetAsciiText(in ReadOnlySpan<byte> data)
    {
#if NETSTANDARD2_0
        return Encoding.ASCII.GetString(data.ToArray());
#else
        return Encoding.ASCII.GetString(data);
#endif
    }

    /// <summary>
    /// Reads the first token of the data as a number.
    /// </summary>
    /// <returns>The number; null when the token is not one.</returns>
    private static PostScriptNumber? ReadNumber(in ReadOnlySpan<byte> data)
    {
        int start = 0;
        SkipWhitespace(data, ref start);

        int end = start;
        while (end < data.Length && !IsTokenTerminator(data[end]))
        {
            end++;
        }

        return ParseNumber(GetAsciiText(data.Slice(start, end - start)));
    }

    private static PostScriptNumber? ParseNumber(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        char first = text[0];
        bool isNumericStart = first == '+' || first == '-' || first == '.' || (first >= '0' && first <= '9');

        if (!isNumericStart)
        {
            return null;
        }

        if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int integer))
        {
            return new PostScriptInteger(integer);
        }

        // Integers outside the integer range are real numbers too.
        if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float real)
            && !float.IsInfinity(real)
            && !float.IsNaN(real))
        {
            return new PostScriptReal(real);
        }

        return ParseRadixNumber(text);
    }

    /// <summary>
    /// Returns whether a text that is not a number has the form of one, so only its value is out of range.
    /// </summary>
    private static bool IsNumberTooLarge(string text)
    {
        if (IsRadixNumber(text))
        {
            return true;
        }

        // The words for infinity are parsed as well, but they are names.
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float real)
            && float.IsInfinity(real)
            && !char.IsLetter(text[text.Length - 1]);
    }

    private static bool IsRadixNumber(string text)
    {
        int separator = text.IndexOf('#');
        if (separator < 0 || separator == text.Length - 1)
        {
            return false;
        }

        uint? radix = ParseUnsignedNumber(text, 0, separator, 10);
        if (radix == null || radix.Value < 2 || radix.Value > 36)
        {
            return false;
        }

        for (int i = separator + 1; i < text.Length; i++)
        {
            uint? digit = GetDigitValue(text[i]);

            if (digit == null || digit.Value >= radix.Value)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Parses a number in the form base#digits. The digits are an unsigned number, whose bits are those of the integer.
    /// </summary>
    private static PostScriptInteger? ParseRadixNumber(string text)
    {
        if (!IsRadixNumber(text))
        {
            return null;
        }

        int separator = text.IndexOf('#');
        uint? radix = ParseUnsignedNumber(text, 0, separator, 10);
        if (radix == null)
        {
            return null;
        }

        uint? value = ParseUnsignedNumber(text, separator + 1, text.Length, radix.Value);
        if (value == null)
        {
            return null;
        }

        return new PostScriptInteger(unchecked((int)value.Value));
    }

    private static uint? ParseUnsignedNumber(string text, int start, int end, uint radix)
    {
        if (start == end)
        {
            return null;
        }

        uint value = 0;
        for (int i = start; i < end; i++)
        {
            uint? digit = GetDigitValue(text[i]);

            if (digit == null || digit.Value >= radix || value > (uint.MaxValue - digit.Value) / radix)
            {
                return null;
            }

            value = (value * radix) + digit.Value;
        }

        return value;
    }

    private static uint? GetDigitValue(char character)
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

    private static bool IsPsWhitespace(byte b) => b == 0x20 || b == 0x09 || b == 0x0D || b == 0x0A || b == 0x0C || b == 0x00;

    private static bool IsTokenTerminator(byte b)
    {
        if (IsPsWhitespace(b))
        {
            return true;
        }

        switch (b)
        {
            case (byte)'%':
            case (byte)'/':
            case (byte)'(':
            case (byte)')':
            case (byte)'{':
            case (byte)'}':
            case (byte)'[':
            case (byte)']':
            case (byte)'<':
            case (byte)'>':
                return true;

            default:
                return false;
        }
    }

    private static void SkipWhitespace(in ReadOnlySpan<byte> data, ref int position)
    {
        int length = data.Length;
        while (position < length)
        {
            byte b = data[position];
            if (IsPsWhitespace(b))
            {
                position++;
                continue;
            }

            if (b == (byte)'%')
            {
                position++;
                while (position < length)
                {
                    byte cc = data[position];
                    if (cc == (byte)'\n' || cc == (byte)'\r')
                    {
                        break;
                    }

                    position++;
                }

                continue;
            }

            break;
        }
    }

    /// <summary>
    /// Restores what a binary block's surroundings are required to look like: the declared length ends
    /// on a delimiter, and a single store operator -- <c>ND</c>/<c>|-</c> for a charstring, <c>NP</c>/
    /// <c>|</c> for a subroutine -- stands between the block and the entry after it. A length that
    /// falls short leaves the rest of the block's own data where that operator belongs, and producers
    /// that drop the operator leave the block and its key stranded on the operand stack; either one
    /// desynchronizes every entry that follows, so both are repaired here.
    /// </summary>
    private void ResynchronizeBinaryBlock(in ReadOnlySpan<byte> data, ref int position, List<PostScriptToken> result)
    {
        int tokenEnd = position;
        while (tokenEnd < data.Length && !IsTokenTerminator(data[tokenEnd]))
        {
            tokenEnd++;
        }

        // The store operator is allowed to follow the block without a delimiter, so what sits between
        // the two is leftover data only when it cannot be an operator name at all. A byte outside
        // printable ASCII gives that away: the declared length ended inside the block's own data.
        if (ContainsNonPrintableByte(data.Slice(position, tokenEnd - position)))
        {
            _logger.LogWarning("Binary block declared length falls {ByteCount} bytes short of its data.", tokenEnd - position);
            position = tokenEnd;
        }

        int nextTokenStart = position;
        SkipWhitespace(data, ref nextTokenStart);

        if (!IsEntryBoundary(data, nextTokenStart) || result.Count < 2)
        {
            return;
        }

        // A charstring is keyed by its glyph name and a subroutine by its index, which is what tells
        // the two store operators apart: the first wraps def, the second put.
        PostScriptToken key = result[result.Count - 2];

        if (key is PostScriptLiteralName)
        {
            result.Add(new PostScriptExecutableName("def"));
        }
        else if (key is PostScriptInteger)
        {
            result.Add(new PostScriptExecutableName("put"));
        }
    }

    private static bool ContainsNonPrintableByte(in ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            if (value < 0x21 || value > 0x7E)
            {
                return true;
            }
        }

        return false;
    }

    // Where the next charstring ('/name'), the next subroutine ('dup') or the close of the dictionary
    // holding them ('end') begins -- none of which a binary block can reach before it has been stored.
    private static bool IsEntryBoundary(in ReadOnlySpan<byte> data, int position)
    {
        if (position >= data.Length)
        {
            return false;
        }

        return data[position] == (byte)'/'
            || StartsWithToken(data, position, "dup"u8)
            || StartsWithToken(data, position, "end"u8);
    }

    private static bool StartsWithToken(in ReadOnlySpan<byte> data, int position, in ReadOnlySpan<byte> token)
    {
        ReadOnlySpan<byte> remaining = data.Slice(position);

        return remaining.StartsWith(token)
            && (remaining.Length == token.Length || IsTokenTerminator(remaining[token.Length]));
    }

    /// <summary>
    /// Reads a string in parentheses.
    /// </summary>
    /// <returns>The characters; null when the string is not closed.</returns>
    private static byte[]? ReadLiteralString(in ReadOnlySpan<byte> data, ref int position)
    {
        position++; // consume '('
        List<byte> builder = [];
        int depth = 1;
        int length = data.Length;
        while (position < length && depth > 0)
        {
            byte b = data[position++];
            if (b == '(')
            {
                depth++;
                builder.Add(b);
            }
            else if (b == ')')
            {
                depth--;
                if (depth > 0)
                {
                    builder.Add(b);
                }
            }
            else if (b == '\\')
            {
                ReadEscapeSequence(data, ref position, builder);
            }
            else if (b == '\r')
            {
                // Every end of line in a string is a line feed.
                SkipLineFeed(data, ref position);
                builder.Add((byte)'\n');
            }
            else
            {
                builder.Add(b);
            }
        }

        return (depth == 0) ? builder.ToArray() : null;
    }

    /// <summary>
    /// Reads what follows a backslash and adds the character it stands for, if any.
    /// </summary>
    private static void ReadEscapeSequence(in ReadOnlySpan<byte> data, ref int position, List<byte> builder)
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
                builder.Add((byte)'\n');
                break;
            }
            case 'r':
            {
                builder.Add((byte)'\r');
                break;
            }
            case 't':
            {
                builder.Add((byte)'\t');
                break;
            }
            case 'b':
            {
                builder.Add((byte)'\b');
                break;
            }
            case 'f':
            {
                builder.Add((byte)'\f');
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
                    builder.Add(escaped);
                    break;
                }

                int value = escaped - '0';
                int end = Math.Min(position + 2, data.Length);

                while (position < end && IsOctalDigit(data[position]))
                {
                    value = (value * 8) + data[position] - '0';
                    position++;
                }

                builder.Add(unchecked((byte)value));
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

    /// <summary>
    /// Reads a string of hexadecimal digits in angle brackets.
    /// </summary>
    /// <returns>The characters; null when the string is not closed or has other characters than digits.</returns>
    private static byte[]? ReadHexString(in ReadOnlySpan<byte> data, ref int position)
    {
        position++; // consume '<'
        List<byte> bytes = [];
        int firstNibble = -1;
        int length = data.Length;
        while (position < length && data[position] != (byte)'>')
        {
            byte b = data[position];

            if (IsPsWhitespace(b))
            {
                position++;
                continue;
            }

            int value = HexCharToInt((char)b);
            if (value == -1)
            {
                return null;
            }

            if (firstNibble == -1)
            {
                firstNibble = value;
            }
            else
            {
                bytes.Add((byte)((firstNibble << 4) | value));
                firstNibble = -1;
            }

            position++;
        }

        if (position == length)
        {
            return null;
        }

        position++; // consume '>'

        if (firstNibble != -1)
        {
            // Odd number of digits: pad with 0
            bytes.Add((byte)(firstNibble << 4));
        }

        return bytes.ToArray();
    }

    /// <summary>
    /// Converts a hex character to its integer value, or -1 if invalid.
    /// </summary>
    private static int HexCharToInt(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'A' && c <= 'F')
        {
            return c - 'A' + 10;
        }

        if (c >= 'a' && c <= 'f')
        {
            return c - 'a' + 10;
        }

        return -1;
    }
}
