using System;
using System.Text;

namespace PdfPixel.Objects;

/// <summary>
/// Extension and helper methods for text encoding used in PDF processing.
/// </summary>
public static class PdfEncodingExtensions
{
    private const int ReplacementCharacter = 0xFFFD;

    // The codes PDFDocEncoding maps differently from Latin-1: 0x18-0x1F and 0x80-0xA0.
    private const byte PdfDocLowStart = 0x18;
    private const byte PdfDocHighStart = 0x80;
    private const string PdfDocLowCharacters = "\u02D8\u02C7\u02C6\u02D9\u02DD\u02DB\u02DA\u02DC";

    private static readonly char[] PdfDocHighCharacters =
    [
        '\u2022', '\u2020', '\u2021', '\u2026', '\u2014', '\u2013', '\u0192', '\u2044', '\u2039', '\u203A', '\u2212',
        '\u2030', '\u201E', '\u201C', '\u201D', '\u2018', '\u2019', '\u201A', '\u2122', '\uFB01', '\uFB02', '\u0141',
        '\u0152', '\u0160', '\u0178', '\u017D', '\u0131', '\u0142', '\u0153', '\u0161', '\u017E', '\u009F', '\u20AC'
    ];

    /// <summary>
    /// The PDF default string encoding (ISO-8859-1 / Latin-1).
    /// </summary>
    public static readonly Encoding PdfDefault = Encoding.GetEncoding("ISO-8859-1");

    /// <summary>
    /// Decodes a span of bytes to a string using the specified encoding.
    /// </summary>
    public static string GetString(this Encoding encoding, in ReadOnlySpan<byte> value)
    {
        if (encoding == null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }

        if (value.Length == 0)
        {
            return string.Empty;
        }

#if NETSTANDARD2_0
        return encoding.GetString(value.ToArray());
#else
        return encoding.GetString(value);
#endif
    }

    /// <summary>
    /// Decodes a <see cref="PdfString"/> into a .NET string using PDF string rules.
    /// Detects UTF-16BE/UTF-16LE/UTF-8 BOMs and decodes accordingly; otherwise decodes as PDFDocEncoding.
    /// </summary>
    /// <param name="value">The PDF string to decode.</param>
    /// <param name="keepEscapeSequence">If true, keeps the language escape sequences bracketed by 0x1B.</param>
    /// <returns>Decoded string.</returns>
    public static string DecodePdfString(this in PdfString value, bool keepEscapeSequence = false)
    {
        if (value.IsEmpty)
        {
            return string.Empty;
        }

        ReadOnlySpan<byte> span = value.Value.Span;

        if (span.IsEmpty)
        {
            return string.Empty;
        }

        if (span[0] >= 0xEF)
        {
            Encoding? encoding = null;

            if (span.Length >= 2 && span[0] == 0xFE && span[1] == 0xFF)
            {
                encoding = Encoding.BigEndianUnicode; // UTF-16BE
                span = span.Slice(2);
                if ((span.Length % 2) == 1)
                {
                    span = span.Slice(0, span.Length - 1);
                }
            }
            else if (span.Length >= 2 && span[0] == 0xFF && span[1] == 0xFE)
            {
                encoding = Encoding.Unicode; // UTF-16LE
                span = span.Slice(2);
                if ((span.Length % 2) == 1)
                {
                    span = span.Slice(0, span.Length - 1);
                }
            }
            else if (span.Length >= 3 && span[0] == 0xEF && span[1] == 0xBB && span[2] == 0xBF)
            {
                encoding = Encoding.UTF8;
                span = span.Slice(3);
            }

            if (encoding != null)
            {
                return CleanupEscapeSequence(encoding.GetString(span), keepEscapeSequence);
            }
        }

        // Language escape sequences exist in Unicode strings only, 0x1B is a character here.
        return DecodePdfDocEncoding(value.Value.Span);
    }

    /// <summary>
    /// Encodes text as a PDF text string that <see cref="DecodePdfString"/> reads back: one byte per character when they
    /// allow it, otherwise UTF-16BE.
    /// </summary>
    /// <param name="text">The text to encode.</param>
    public static PdfString EncodePdfString(this string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (IsSingleByteText(text))
        {
            return PdfString.FromString(text);
        }

        return new PdfString([0xFE, 0xFF, .. Encoding.BigEndianUnicode.GetBytes(text)]);
    }

    /// <summary>
    /// Returns the Unicode code point starting at <paramref name="index"/>; an unpaired surrogate reads as U+FFFD.
    /// </summary>
    /// <param name="text">The text to read from.</param>
    /// <param name="index">The index of the code point's first UTF-16 code unit.</param>
    /// <param name="length">The number of UTF-16 code units the code point occupies.</param>
    public static int GetCodePoint(this string text, int index, out int length)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (char.IsSurrogatePair(text, index))
        {
            length = 2;
            return char.ConvertToUtf32(text[index], text[index + 1]);
        }

        length = 1;
        if (char.IsSurrogate(text[index]))
        {
            return ReplacementCharacter;
        }

        return text[index];
    }

    /// <summary>
    /// Whether Latin-1 and PDFDocEncoding have the same codes for <paramref name="text"/>, and they cannot be taken for a
    /// byte order mark.
    /// </summary>
    private static bool IsSingleByteText(string text)
    {
        if (text.Length > 0 && text[0] >= 0xEF)
        {
            return false;
        }

        foreach (char character in text)
        {
            bool isSameCode = character switch
            {
                >= (char)PdfDocLowStart and < (char)(PdfDocLowStart + 8) => false,
                >= (char)PdfDocHighStart and <= (char)0xA0 => false,
                _ => character <= 0xFF
            };

            if (!isSameCode)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Decodes PDFDocEncoding (Annex D.3); codes it leaves undefined read as in Latin-1.
    /// </summary>
    private static string DecodePdfDocEncoding(in ReadOnlySpan<byte> bytes)
    {
        var characters = new char[bytes.Length];

        for (int index = 0; index < bytes.Length; index++)
        {
            byte code = bytes[index];
            characters[index] = code switch
            {
                >= PdfDocLowStart and < PdfDocLowStart + 8 => PdfDocLowCharacters[code - PdfDocLowStart],
                >= PdfDocHighStart and <= 0xA0 => PdfDocHighCharacters[code - PdfDocHighStart],
                _ => (char)code
            };
        }

        return new string(characters);
    }

    private static string CleanupEscapeSequence(string result, bool keepEscapeSequence)
    {
        if (keepEscapeSequence || !result.Contains("\x1b"))
        {
            return result;
        }

        StringBuilder builder = new(result.Length);
        int index = 0;

        while (index < result.Length)
        {
            int escapeStart = result.IndexOf('\x1b', index);

            if (escapeStart < 0)
            {
                builder.Append(result, index, result.Length - index);
                break;
            }

            builder.Append(result, index, escapeStart - index);
            int escapeEnd = result.IndexOf('\x1b', escapeStart + 1);

            if (escapeEnd < 0)
            {
                break;
            }

            index = escapeEnd + 1;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Decodes a <c>ReadOnlyMemory&lt;byte&gt;</c> to a string using the specified encoding.
    /// </summary>
    public static string GetString(this Encoding encoding, in ReadOnlyMemory<byte> value)
    {
        if (encoding == null)
        {
            throw new ArgumentNullException(nameof(encoding));
        }

        if (value.Length == 0)
        {
            return string.Empty;
        }

        return encoding.GetString(value.Span);
    }
}
