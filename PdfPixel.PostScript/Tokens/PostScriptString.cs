using System;
using System.Text;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// String literal token.
/// </summary>
public sealed class PostScriptString : PostScriptToken
{
    /// <summary>
    /// Initializes the string token wrapping the supplied byte array.
    /// </summary>
    /// <param name="value">The raw byte data representing the PostScript string contents.</param>
    public PostScriptString(byte[] value) => Data = value;

    /// <summary>
    /// Gets the raw byte data of this PostScript string.
    /// </summary>
    public byte[] Data { get; }

    /// <summary>
    /// Returns a diagnostic string showing the string content decoded as UTF-8.
    /// </summary>
    public override string ToString()
    {
        if (Data == null)
        {
            return "String: (null)";
        }

        return "String: \"" + Encoding.UTF8.GetString(Data) + "\"";
    }

    /// <summary>
    /// Converts the string to text, one character per byte.
    /// </summary>
    /// <returns>A new string.</returns>
    public string ToText()
    {
        if (Data == null)
        {
            return string.Empty;
        }

        var characters = new char[Data.Length];

        for (int i = 0; i < characters.Length; i++)
        {
            characters[i] = (char)Data[i];
        }

        return new string(characters);
    }

    /// <summary>
    /// Returns true when <paramref name="other"/> is a string or a name with the same characters.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other)
    {
        return other switch
        {
            PostScriptString => CompareToToken(other) == 0,
            PostScriptLiteralName literalName => HasCharacters(literalName.Name),
            PostScriptExecutableName executableName => HasCharacters(executableName.Name.Text),
            _ => false
        };
    }

    private bool HasCharacters(string text)
    {
        if (Data == null || text == null || Data.Length != text.Length)
        {
            return false;
        }

        for (int i = 0; i < Data.Length; i++)
        {
            if (Data[i] != text[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns a hash code of the characters, the same as that of an equal name.
    /// </summary>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(ToText());

    /// <summary>
    /// Compares this string's bytes lexicographically to another string token's bytes.
    /// Throws if <paramref name="other"/> is not a string token.
    /// </summary>
    /// <param name="other">The token to compare against.</param>
    /// <returns>A negative value, zero, or a positive value indicating relative ordering.</returns>
    public override int CompareToToken(PostScriptToken? other)
    {
        if (other == null)
        {
            return 1;
        }

        if (other is not PostScriptString otherString)
        {
            throw new InvalidOperationException("String comparison requires string operand.");
        }

        byte[] a = Data;
        byte[] b = otherString.Data;

        if (ReferenceEquals(a, b))
        {
            return 0;
        }

        if (a == null)
        {
            return -1;
        }

        if (b == null)
        {
            return 1;
        }

        int minLength = Math.Min(a.Length, b.Length);

        for (int i = 0; i < minLength; i++)
        {
            int difference = a[i].CompareTo(b[i]);

            if (difference != 0)
            {
                return difference;
            }
        }

        return a.Length.CompareTo(b.Length);
    }

    /// <summary>
    /// Returns the byte at the specified index as a <see cref="PostScriptInteger"/>.
    /// Throws if the index is out of range or the key is not an integer.
    /// </summary>
    /// <param name="keyOrIndex">A <see cref="PostScriptInteger"/> token containing the zero-based index.</param>
    /// <returns>A <see cref="PostScriptInteger"/> holding the byte value at the specified position.</returns>
    public override PostScriptToken GetValue(PostScriptToken keyOrIndex)
    {
        EnsureAccess(PostScriptAccessOperation.Read);
        if (keyOrIndex is not PostScriptInteger integer)
        {
            throw new InvalidOperationException("typecheck: string index must be integer");
        }

        if (Data == null)
        {
            throw new InvalidOperationException("rangecheck: string is null");
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= Data.Length)
        {
            throw new InvalidOperationException("rangecheck: string index out of range");
        }

        return new PostScriptInteger(Data[index]);
    }

    /// <summary>
    /// Writes a byte value (0-255) at the specified index within the string data.
    /// Throws if the key or value is not an integer, the index is out of range, or the replacement code is out of range.
    /// </summary>
    /// <param name="keyOrIndex">A <see cref="PostScriptInteger"/> token containing the zero-based index.</param>
    /// <param name="value">A <see cref="PostScriptInteger"/> token whose value (0-255) is written to the string.</param>
    public override void SetValue(PostScriptToken keyOrIndex, PostScriptToken value)
    {
        EnsureAccess(PostScriptAccessOperation.Modify);
        if (keyOrIndex is not PostScriptInteger integer || value is not PostScriptInteger replacement)
        {
            throw new InvalidOperationException("typecheck: string set expects integer index and integer value");
        }

        if (Data == null)
        {
            throw new InvalidOperationException("rangecheck: string is null");
        }

        int index = integer.IntegerValue;
        if (index < 0 || index >= Data.Length)
        {
            throw new InvalidOperationException("rangecheck: string index out of range");
        }

        int item = replacement.IntegerValue;
        if (item < 0 || item > 255)
        {
            throw new InvalidOperationException("rangecheck: replacement code outside 0-255");
        }

        Data[index] = (byte)item;
    }
}
