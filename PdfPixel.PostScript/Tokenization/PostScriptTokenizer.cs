using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Converts the characters of one program to tokens. A procedure is one token.
/// </summary>
internal sealed class PostScriptTokenizer
{
    private readonly ILogger _logger;
    private readonly PostScriptBinaryBlockReader _binaryBlockReader;
    private readonly List<PostScriptToken> _tokens = [];

    // The indices in the tokens where the contents of each open procedure start.
    private readonly Stack<int> _procedureStarts = [];

    public PostScriptTokenizer(ILogger logger)
    {
        _logger = logger;
        _binaryBlockReader = new PostScriptBinaryBlockReader(logger);
    }

    public PostScriptTokenizationStatus Status { get; private set; }

    public PostScriptError? Error { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// Reads a program up to its end or to the first error.
    /// </summary>
    public List<PostScriptToken> Tokenize(in ReadOnlySpan<byte> data)
    {
        int position = 0;

        while (ReadObject(data, ref position) != null)
        {
            // Every object is kept in the tokens.
        }

        return _tokens;
    }

    /// <summary>
    /// Reads the next object, and the white space character that ends a name or a number.
    /// </summary>
    /// <returns>The object, or null at the end of the program or after an error.</returns>
    public PostScriptToken? ReadObject(in ReadOnlySpan<byte> data, ref int position)
    {
        int start = _tokens.Count;
        PostScriptCharacters.SkipWhitespace(data, ref position);

        while (position < data.Length && Status == PostScriptTokenizationStatus.Reading)
        {
            ReadToken(data, ref position);

            if (_procedureStarts.Count == 0 && _tokens.Count > start)
            {
                return _tokens[_tokens.Count - 1];
            }

            PostScriptCharacters.SkipWhitespace(data, ref position);
        }

        EndReading(position);
        return null;
    }

    private void EndReading(int position)
    {
        if (_procedureStarts.Count > 0)
        {
            DropOpenProcedures();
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

    private void ReadToken(in ReadOnlySpan<byte> data, ref int position)
    {
        switch ((char)data[position])
        {
            case '{':
            {
                position++;
                _procedureStarts.Push(_tokens.Count);
                break;
            }
            case '}':
            {
                position++;
                CloseProcedure();
                break;
            }
            case '[':
            {
                position++;
                _tokens.Add(new PostScriptExecutableName("["));
                break;
            }
            case ']':
            {
                position++;
                _tokens.Add(new PostScriptExecutableName("]"));
                break;
            }
            case '(':
            {
                AddString(PostScriptStringReader.ReadLiteral(data, ref position), "string without a closing parenthesis");
                break;
            }
            case '<' when IsDoubled(data, position):
            {
                position += 2;
                _tokens.Add(new PostScriptExecutableName("<<"));
                break;
            }
            case '<' when position + 1 < data.Length && data[position + 1] == (byte)'~':
            {
                AddString(PostScriptStringReader.ReadBase85(data, ref position), "invalid base-85 string");
                break;
            }
            case '<':
            {
                AddString(PostScriptStringReader.ReadHexadecimal(data, ref position), "invalid hexadecimal string");
                break;
            }
            case '>' when IsDoubled(data, position):
            {
                position += 2;
                _tokens.Add(new PostScriptExecutableName(">>"));
                break;
            }
            case '>':
            case ')':
            {
                _logger.LogWarning("Unexpected closing character in PostScript data at byte {Position}.", position);
                position++;
                break;
            }
            case '/' when IsDoubled(data, position):
            {
                position += 2;
                _tokens.Add(new PostScriptImmediateName(PostScriptCharacters.ReadText(data, ref position)));
                PostScriptCharacters.SkipSeparator(data, ref position);
                break;
            }
            case '/':
            {
                position++;
                _tokens.Add(new PostScriptLiteralName(PostScriptCharacters.ReadText(data, ref position)));
                PostScriptCharacters.SkipSeparator(data, ref position);
                break;
            }
            default:
            {
                ReadNameOrNumber(data, ref position);
                break;
            }
        }
    }

    private void ReadNameOrNumber(in ReadOnlySpan<byte> data, ref int position)
    {
        string text = PostScriptCharacters.ReadText(data, ref position);
        PostScriptNumber? number = PostScriptNumberParser.Parse(text);

        if (PostScriptBinaryBlockReader.IsBlockOperator(text))
        {
            _binaryBlockReader.Read(data, ref position, _tokens);
        }
        else if (number != null)
        {
            _tokens.Add(number);
            PostScriptCharacters.SkipSeparator(data, ref position);
        }
        else if (PostScriptNumberParser.IsTooLarge(text))
        {
            Fail(PostScriptError.LimitCheck, "number too large: " + text);
        }
        else
        {
            _tokens.Add(new PostScriptExecutableName(text));
            PostScriptCharacters.SkipSeparator(data, ref position);
        }
    }

    private void AddString(byte[]? characters, string errorMessage)
    {
        if (characters == null)
        {
            Fail(PostScriptError.SyntaxError, errorMessage);
        }
        else
        {
            _tokens.Add(new PostScriptString(characters));
        }
    }

    private void CloseProcedure()
    {
        if (_procedureStarts.Count == 0)
        {
            Fail(PostScriptError.SyntaxError, "closing brace without an opening one");
        }
        else
        {
            int start = _procedureStarts.Pop();
            var body = new PostScriptToken[_tokens.Count - start];

            _tokens.CopyTo(start, body, 0, body.Length);
            _tokens.RemoveRange(start, body.Length);
            _tokens.Add(new PostScriptProcedure(body));
        }
    }

    // A procedure is an object only once it is closed.
    private void DropOpenProcedures()
    {
        // An error before the end of the data is the reason why the procedure is not closed.
        if (Status == PostScriptTokenizationStatus.Reading)
        {
            Fail(PostScriptError.SyntaxError, "procedure without a closing brace");
        }

        int start = _procedureStarts.Last();
        _tokens.RemoveRange(start, _tokens.Count - start);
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
