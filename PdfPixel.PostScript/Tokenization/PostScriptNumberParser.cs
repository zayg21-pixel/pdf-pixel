using PdfPixel.PostScript.Tokens;
using System;
using System.Globalization;

namespace PdfPixel.PostScript.Tokenization;

internal static class PostScriptNumberParser
{
    public const int MinimumRadix = 2;
    public const int MaximumRadix = 36;

    private const char RadixSeparator = '#';

    /// <summary>
    /// Reads the first token of the data as a number.
    /// </summary>
    public static PostScriptNumber? Read(in ReadOnlySpan<byte> data)
    {
        int position = 0;
        PostScriptCharacters.SkipWhitespace(data, ref position);

        return Parse(PostScriptCharacters.ReadText(data, ref position));
    }

    public static PostScriptNumber? Parse(string text)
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
    /// Returns whether a text has the form of a number with a value out of range.
    /// </summary>
    public static bool IsTooLarge(string text)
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
        int separator = text.IndexOf(RadixSeparator);
        if (separator < 0 || separator == text.Length - 1)
        {
            return false;
        }

        uint? radix = ParseUnsignedNumber(text, 0, separator, 10);
        if (radix == null || radix.Value < MinimumRadix || radix.Value > MaximumRadix)
        {
            return false;
        }

        for (int i = separator + 1; i < text.Length; i++)
        {
            uint? digit = PostScriptCharacters.GetDigitValue(text[i]);

            if (digit == null || digit.Value >= radix.Value)
            {
                return false;
            }
        }

        return true;
    }

    // The digits are an unsigned number, whose bits are those of the integer.
    private static PostScriptInteger? ParseRadixNumber(string text)
    {
        if (!IsRadixNumber(text))
        {
            return null;
        }

        int separator = text.IndexOf(RadixSeparator);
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
            uint? digit = PostScriptCharacters.GetDigitValue(text[i]);

            if (digit == null || digit.Value >= radix || value > (uint.MaxValue - digit.Value) / radix)
            {
                return null;
            }

            value = (value * radix) + digit.Value;
        }

        return value;
    }
}
