using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Program encrypted for the <c>eexec</c> operator, as binary data or as hexadecimal digits.
/// </summary>
internal sealed class PostScriptEncryptedProgram
{
    private const ushort Key = 55665;
    private const int RandomByteCount = 4;

    // Digits of the random bytes.
    private const int HexadecimalPrefixLength = 2 * RandomByteCount;

    private readonly ReadOnlyMemory<byte> _data;
    private readonly int _start;
    private readonly bool _isHexadecimal;

    /// <summary>
    /// Initializes the program.
    /// </summary>
    /// <param name="data">The data after the operator. It can go on after the encrypted part.</param>
    public PostScriptEncryptedProgram(in ReadOnlyMemory<byte> data)
    {
        _data = data;
        _start = CountLeadingWhitespace(data.Span);
        _isHexadecimal = IsHexadecimal(data.Span.Slice(_start));
    }

    public PostScriptFile Decrypt()
    {
        ReadOnlySpan<byte> encryptedData = _data.Span.Slice(_start);

        if (_isHexadecimal)
        {
            encryptedData = DecodeHexadecimal(encryptedData);
        }

        return new PostScriptFile(PostScriptCipher.Decrypt(encryptedData, Key, RandomByteCount));
    }

    /// <summary>
    /// Returns the length of the part of the data that holds the first bytes of the decrypted program.
    /// </summary>
    public int GetEncryptedLength(int decryptedLength)
    {
        int byteCount = RandomByteCount + decryptedLength;

        if (!_isHexadecimal)
        {
            return Math.Min(_start + byteCount, _data.Length);
        }

        ReadOnlySpan<byte> data = _data.Span;
        int remainingDigitCount = 2 * byteCount;
        int position = _start;

        while (position < data.Length && remainingDigitCount > 0)
        {
            if (PostScriptCharacters.GetHexadecimalValue(data[position]) != null)
            {
                remainingDigitCount--;
            }

            position++;
        }

        return position;
    }

    // The other white space characters can be the first byte of binary data.
    private static int CountLeadingWhitespace(in ReadOnlySpan<byte> data)
    {
        int count = 0;

        while (count < data.Length && (data[count] == 0x20 || data[count] == 0x09 || data[count] == 0x0D || data[count] == 0x0A))
        {
            count++;
        }

        return count;
    }

    private static bool IsHexadecimal(in ReadOnlySpan<byte> data)
    {
        if (data.Length < HexadecimalPrefixLength)
        {
            return false;
        }

        foreach (byte value in data.Slice(0, HexadecimalPrefixLength))
        {
            if (PostScriptCharacters.GetHexadecimalValue(value) == null)
            {
                return false;
            }
        }

        return true;
    }

    private static byte[] DecodeHexadecimal(in ReadOnlySpan<byte> data)
    {
        var decodedData = new byte[data.Length / 2];
        int position = 0;
        int count = PostScriptStringReader.ReadHexadecimalDigits(data, ref position, decodedData);
        Array.Resize(ref decodedData, count);

        return decodedData;
    }
}
