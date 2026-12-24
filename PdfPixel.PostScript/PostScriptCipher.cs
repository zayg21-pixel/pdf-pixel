using System;

namespace PdfPixel.PostScript;

/// <summary>
/// The cipher of programs encrypted for the <c>eexec</c> operator and of Type 1 charstrings.
/// </summary>
public static class PostScriptCipher
{
    private const int Multiplier = 52845;
    private const int Increment = 22719;

    /// <summary>
    /// Decrypts data.
    /// </summary>
    /// <param name="encryptedData">The encrypted data.</param>
    /// <param name="key">The initial key.</param>
    /// <param name="randomByteCount">The number of random bytes at the start of the decrypted data, which are left out.</param>
    /// <returns>The decrypted data after the random bytes; empty when there is none.</returns>
    public static byte[] Decrypt(in ReadOnlySpan<byte> encryptedData, ushort key, int randomByteCount)
    {
        var decryptedData = new byte[Math.Max(encryptedData.Length - randomByteCount, 0)];

        for (int i = 0; i < encryptedData.Length; i++)
        {
            byte value = encryptedData[i];

            if (i >= randomByteCount)
            {
                decryptedData[i - randomByteCount] = (byte)(value ^ (key >> 8));
            }

            key = unchecked((ushort)(((value + key) * Multiplier) + Increment));
        }

        return decryptedData;
    }
}
