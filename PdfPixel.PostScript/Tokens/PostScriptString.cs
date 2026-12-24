using System;
using System.Text;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// String literal token.
/// </summary>
public sealed class PostScriptString : PostScriptComposite
{
    private readonly PostScriptStringValue _value;
    private readonly int _length;

    /// <summary>
    /// Initializes the string token wrapping the supplied byte array.
    /// </summary>
    /// <param name="value">The raw byte data representing the PostScript string contents.</param>
    public PostScriptString(byte[] value)
    {
        if (value == null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        _value = new PostScriptStringValue(value);
        _length = value.Length;
    }

    private PostScriptString(PostScriptStringValue value, int length)
    {
        _value = value;
        _length = length;
    }

    /// <summary>
    /// Gets the raw byte data of this PostScript string.
    /// </summary>
    public Span<byte> Data => _value.Data.AsSpan(0, _length);

    /// <inheritdoc />
    public override PostScriptValue SharedValue => _value;

    /// <summary>
    /// Returns a diagnostic string showing the string content decoded as UTF-8.
    /// </summary>
    public override string ToString() => "String: \"" + Encoding.UTF8.GetString(_value.Data, 0, _length) + "\"";

    /// <summary>
    /// Creates a string from text, one byte per character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A new string.</returns>
    public static PostScriptString FromText(string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        var data = new byte[text.Length];

        for (int i = 0; i < data.Length; i++)
        {
            data[i] = unchecked((byte)text[i]);
        }

        return new PostScriptString(data);
    }

    /// <summary>
    /// Converts the string to text, one character per byte.
    /// </summary>
    /// <returns>A new string.</returns>
    public string ToText()
    {
        var characters = new char[_length];

        for (int i = 0; i < characters.Length; i++)
        {
            characters[i] = (char)_value.Data[i];
        }

        return new string(characters);
    }

    /// <summary>
    /// Replaces the first bytes by those of another string. Throws when this string is shorter.
    /// </summary>
    /// <param name="source">The string to copy.</param>
    /// <returns>The replaced part, sharing its bytes with this string.</returns>
    public PostScriptString CopyFrom(PostScriptString source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        EnsureAccess(PostScriptAccessOperation.Modify);

        if (source._length > _length)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "string to copy into is too short");
        }

        source.Data.CopyTo(Data);
        return new PostScriptString(_value, source._length);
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
        if (text == null || _length != text.Length)
        {
            return false;
        }

        for (int i = 0; i < _length; i++)
        {
            if (_value.Data[i] != text[i])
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
            throw new PostScriptException(PostScriptError.TypeCheck, "comparison of a string and another type: " + other);
        }

        return Data.SequenceCompareTo(otherString.Data);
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
        return new PostScriptInteger(Data[GetIndex(keyOrIndex, _length)]);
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
        if (value is not PostScriptInteger replacement)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "character code is not an integer: " + value);
        }

        int index = GetIndex(keyOrIndex, _length);

        int item = replacement.IntegerValue;
        if (item < 0 || item > 255)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "character code outside 0-255: " + value);
        }

        Data[index] = (byte)item;
    }
}
