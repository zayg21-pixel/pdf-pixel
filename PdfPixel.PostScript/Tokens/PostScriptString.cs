using System;
using System.Text;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// String literal token.
/// </summary>
public sealed class PostScriptString : PostScriptSequence
{
    private readonly PostScriptStringValue _value;

    /// <summary>
    /// Initializes the string token wrapping the supplied byte array.
    /// </summary>
    /// <param name="value">The raw byte data representing the PostScript string contents.</param>
    public PostScriptString(byte[] value)
        : base((value ?? throw new ArgumentNullException(nameof(value))).Length)
    {
        _value = new PostScriptStringValue(value);
    }

    private PostScriptString(PostScriptString source, int index, int count)
        : base(source, index, count)
    {
        _value = source._value;
        IsExecutable = source.IsExecutable;
    }

    /// <summary>
    /// Gets the raw byte data of this PostScript string.
    /// </summary>
    public Span<byte> Data => _value.Data.AsSpan(Offset, Length);

    /// <inheritdoc />
    public override PostScriptValue SharedValue => _value;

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
        ReadOnlySpan<byte> data = Data;
        var characters = new char[data.Length];

        for (int i = 0; i < characters.Length; i++)
        {
            characters[i] = (char)data[i];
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

    private static void AppendSyntax(StringBuilder builder, byte character)
    {
        switch ((char)character)
        {
            case '(':
            case ')':
            case '\\':
            {
                builder.Append('\\').Append((char)character);
                break;
            }
            case '\n':
            {
                builder.Append("\\n");
                break;
            }
            case '\r':
            {
                builder.Append("\\r");
                break;
            }
            case '\t':
            {
                builder.Append("\\t");
                break;
            }
            case '\b':
            {
                builder.Append("\\b");
                break;
            }
            case '\f':
            {
                builder.Append("\\f");
                break;
            }
            case < ' ' or > '~':
            {
                builder.Append('\\').Append(Convert.ToString(character, 8).PadLeft(3, '0'));
                break;
            }
            default:
            {
                builder.Append((char)character);
                break;
            }
        }
    }

    private bool HasCharacters(string text)
    {
        ReadOnlySpan<byte> data = Data;
        if (text == null || data.Length != text.Length)
        {
            return false;
        }

        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] != text[i])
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
        return new PostScriptInteger(Data[GetIndex(keyOrIndex)]);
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

        int index = GetIndex(keyOrIndex);

        int item = replacement.IntegerValue;
        if (item < 0 || item > 255)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "character code outside 0-255: " + value);
        }

        Data[index] = (byte)item;
    }

    private protected override PostScriptSequence CreateInterval(int index, int count) => new PostScriptString(this, index, count);

    private protected override void CopyElements(PostScriptSequence source, int index)
    {
        if (source is not PostScriptString text)
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "object to copy into a string is not a string: " + source);
        }

        text.Data.CopyTo(Data.Slice(index));
    }

    /// <summary>
    /// Returns the string in PostScript syntax, not its text: in parentheses and with escape sequences.
    /// </summary>
    public override string ToString()
    {
        if (!IsReadable)
        {
            return "-string-";
        }

        StringBuilder builder = new("(");

        foreach (byte character in Data)
        {
            AppendSyntax(builder, character);
        }

        return builder.Append(')').ToString();
    }
}
