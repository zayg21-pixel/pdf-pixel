using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;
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

    /// <summary>
    /// Initializes the tokenizer.
    /// </summary>
    /// <param name="logger">Logger for malformed data.</param>
    public PostScriptTokenizer(ILogger logger)
    {
        _logger = logger;
        _binaryBlockReader = new PostScriptBinaryBlockReader(logger);
    }

    /// <summary>
    /// Gets how far the program is read.
    /// </summary>
    public PostScriptTokenizationStatus Status { get; private set; }

    /// <summary>
    /// Gets the message of the error that ended the reading; null when there is none.
    /// </summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// Reads a program up to its end or to the first error.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <returns>The tokens before the error, or all of them.</returns>
    public List<PostScriptToken> Tokenize(in ReadOnlySpan<byte> data)
    {
        int position = 0;
        PostScriptCharacters.SkipWhitespace(data, ref position);

        while (position < data.Length && Status == PostScriptTokenizationStatus.Reading)
        {
            ReadToken(data, ref position);
            PostScriptCharacters.SkipWhitespace(data, ref position);
        }

        if (_procedureStarts.Count > 0)
        {
            DropOpenProcedures();
        }

        if (Status == PostScriptTokenizationStatus.Error)
        {
            _logger.LogWarning("PostScript is read only up to an error at byte {Position}: {Error}", position, ErrorMessage);
        }
        else
        {
            Status = PostScriptTokenizationStatus.Completed;
        }

        return _tokens;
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
                AddString(PostScriptStringReader.ReadLiteral(data, ref position), "syntaxerror: string without a closing parenthesis");
                break;
            }
            case '<' when IsDoubled(data, position):
            {
                position += 2;
                _tokens.Add(new PostScriptExecutableName("<<"));
                break;
            }
            case '<':
            {
                AddString(PostScriptStringReader.ReadHexadecimal(data, ref position), "syntaxerror: invalid hexadecimal string");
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
            case '/':
            {
                position++;
                _tokens.Add(new PostScriptLiteralName(PostScriptCharacters.ReadText(data, ref position)));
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
        }
        else if (PostScriptNumberParser.IsTooLarge(text))
        {
            Fail("limitcheck: number too large: " + text);
        }
        else
        {
            _tokens.Add(new PostScriptExecutableName(text));
        }
    }

    private void AddString(byte[]? characters, string errorMessage)
    {
        if (characters == null)
        {
            Fail(errorMessage);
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
            Fail("syntaxerror: closing brace without an opening one");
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
            Fail("syntaxerror: procedure without a closing brace");
        }

        int start = _procedureStarts.Last();
        _tokens.RemoveRange(start, _tokens.Count - start);
    }

    private void Fail(string message)
    {
        Status = PostScriptTokenizationStatus.Error;
        ErrorMessage = message;
    }

    private static bool IsDoubled(in ReadOnlySpan<byte> data, int position)
        => position + 1 < data.Length && data[position + 1] == data[position];
}
