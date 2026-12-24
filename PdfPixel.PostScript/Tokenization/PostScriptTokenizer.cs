using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Reads the objects of one program from its characters, one after the other. A procedure is one object.
/// </summary>
internal sealed class PostScriptTokenizer
{
    private readonly ILogger _logger;

    // The elements of all open procedures, and the indices where those of each one start.
    private readonly List<PostScriptToken> _elements = [];
    private readonly Stack<int> _procedureStarts = [];

    public PostScriptTokenizer(ILogger logger) => _logger = logger;

    public PostScriptTokenizationStatus Status { get; private set; }

    public PostScriptError? Error { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// Reads the next object, and the white space character that ends a name or a number.
    /// </summary>
    /// <returns>The object, or null at the end of the program or after an error.</returns>
    public PostScriptToken? ReadObject(in ReadOnlySpan<byte> data, ref int position)
    {
        PostScriptCharacters.SkipWhitespace(data, ref position);

        while (position < data.Length && Status == PostScriptTokenizationStatus.Reading)
        {
            PostScriptToken? token = ReadToken(data, ref position);

            if (token != null)
            {
                if (_procedureStarts.Count == 0)
                {
                    return token;
                }

                _elements.Add(token);
            }

            PostScriptCharacters.SkipWhitespace(data, ref position);
        }

        EndReading(position);
        return null;
    }

    private void EndReading(int position)
    {
        // An error before the end of the data is the reason why a procedure is not closed.
        if (_procedureStarts.Count > 0 && Status == PostScriptTokenizationStatus.Reading)
        {
            Fail(PostScriptError.SyntaxError, "procedure without a closing brace");
        }

        if (Status == PostScriptTokenizationStatus.Error)
        {
            _logger.LogWarning("PostScript is read only up to an error at byte {Position}: {Error}", position, ErrorMessage);
            ErrorMessage += ", at byte " + position.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            Status = PostScriptTokenizationStatus.Completed;
        }
    }

    /// <summary>
    /// Reads up to the end of the next token.
    /// </summary>
    /// <returns>The object the token completes; null when it completes none.</returns>
    private PostScriptToken? ReadToken(in ReadOnlySpan<byte> data, ref int position)
    {
        switch ((char)data[position])
        {
            case '{':
            {
                position++;
                _procedureStarts.Push(_elements.Count);
                return null;
            }
            case '}':
            {
                position++;
                return CloseProcedure();
            }
            case '[':
            {
                position++;
                return new PostScriptExecutableName(PostScriptOperator.ArrayStart);
            }
            case ']':
            {
                position++;
                return new PostScriptExecutableName(PostScriptOperator.ArrayEnd);
            }
            case '(':
            {
                return CreateString(PostScriptStringReader.ReadLiteral(data, ref position), "string without a closing parenthesis");
            }
            case '<' when IsDoubled(data, position):
            {
                position += 2;
                return new PostScriptExecutableName(PostScriptOperator.DictionaryStart);
            }
            case '<' when position + 1 < data.Length && data[position + 1] == (byte)'~':
            {
                return CreateString(PostScriptStringReader.ReadBase85(data, ref position), "invalid base-85 string");
            }
            case '<':
            {
                return CreateString(PostScriptStringReader.ReadHexadecimal(data, ref position), "invalid hexadecimal string");
            }
            case '>' when IsDoubled(data, position):
            {
                position += 2;
                return new PostScriptExecutableName(PostScriptOperator.DictionaryEnd);
            }
            case '>':
            case ')':
            {
                _logger.LogWarning("Unexpected closing character in PostScript data at byte {Position}.", position);
                position++;
                return null;
            }
            case '/' when IsDoubled(data, position):
            {
                position += 2;
                PostScriptImmediateName name = new(PostScriptCharacters.ReadText(data, ref position));
                PostScriptCharacters.SkipSeparator(data, ref position);
                return name;
            }
            case '/':
            {
                position++;
                PostScriptLiteralName name = new(PostScriptCharacters.ReadText(data, ref position));
                PostScriptCharacters.SkipSeparator(data, ref position);
                return name;
            }
            default:
            {
                return ReadNameOrNumber(data, ref position);
            }
        }
    }

    private PostScriptToken? ReadNameOrNumber(in ReadOnlySpan<byte> data, ref int position)
    {
        string text = PostScriptCharacters.ReadText(data, ref position);
        PostScriptNumber? number = PostScriptNumberParser.Parse(text);

        if (number == null && PostScriptNumberParser.IsTooLarge(text))
        {
            Fail(PostScriptError.LimitCheck, "number too large: " + text);
            return null;
        }

        PostScriptCharacters.SkipSeparator(data, ref position);

        if (number != null)
        {
            return number;
        }

        return new PostScriptExecutableName(text);
    }

    private PostScriptString? CreateString(byte[]? characters, string errorMessage)
    {
        if (characters == null)
        {
            Fail(PostScriptError.SyntaxError, errorMessage);
            return null;
        }

        return new PostScriptString(characters);
    }

    private PostScriptProcedure? CloseProcedure()
    {
        if (_procedureStarts.Count == 0)
        {
            Fail(PostScriptError.SyntaxError, "closing brace without an opening one");
            return null;
        }

        int start = _procedureStarts.Pop();
        var body = new PostScriptToken[_elements.Count - start];

        _elements.CopyTo(start, body, 0, body.Length);
        _elements.RemoveRange(start, body.Length);

        return new PostScriptProcedure(body);
    }

    private void Fail(PostScriptError error, string message)
    {
        Status = PostScriptTokenizationStatus.Error;
        Error = error;
        ErrorMessage = message;
    }

    private static bool IsDoubled(in ReadOnlySpan<byte> data, int position)
        => position + 1 < data.Length && data[position + 1] == data[position];
}
