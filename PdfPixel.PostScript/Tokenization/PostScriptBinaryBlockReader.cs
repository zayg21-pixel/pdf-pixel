using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Reads the binary data of charstrings and subroutines in Type 1 font programs.
/// </summary>
internal sealed class PostScriptBinaryBlockReader
{
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the reader.
    /// </summary>
    /// <param name="logger">Logger for malformed data.</param>
    public PostScriptBinaryBlockReader(ILogger logger) => _logger = logger;

    /// <summary>
    /// Returns whether a name is one of those that binary data follows.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when binary data follows.</returns>
    public static bool IsBlockOperator(string name) => name == "RD" || name == "-|";

    /// <summary>
    /// Reads the data after the operator. It takes the place of its length, the last token.
    /// </summary>
    /// <param name="data">The characters of the program.</param>
    /// <param name="position">The position after the operator, moved past the data.</param>
    /// <param name="tokens">The tokens before the operator.</param>
    public void Read(in ReadOnlySpan<byte> data, ref int position, List<PostScriptToken> tokens)
    {
        if (tokens.Count == 0 || tokens[tokens.Count - 1] is not PostScriptInteger length)
        {
            _logger.LogWarning("Binary block encountered without preceding length number.");
            return;
        }

        // Exactly one white space character stands between the operator and the data.
        int start = position;
        if (start < data.Length && PostScriptCharacters.IsWhitespace(data[start]))
        {
            start++;
        }

        int byteCount = length.IntegerValue;
        if (byteCount < 0 || byteCount > data.Length - start)
        {
            _logger.LogWarning("Binary block length out of range: {ByteCount}", byteCount);
            return;
        }

        tokens[tokens.Count - 1] = new PostScriptBinaryString(data.Slice(start, byteCount).ToArray());
        position = start + byteCount;

        Resynchronize(data, ref position, tokens);
    }

    /// <summary>
    /// Restores what a binary block's surroundings are required to look like: the declared length ends
    /// on a delimiter, and a single store operator -- <c>ND</c>/<c>|-</c> for a charstring, <c>NP</c>/
    /// <c>|</c> for a subroutine -- stands between the block and the entry after it. A length that
    /// falls short leaves the rest of the block's own data where that operator belongs, and producers
    /// that drop the operator leave the block and its key stranded on the operand stack; either one
    /// desynchronizes every entry that follows, so both are repaired here.
    /// </summary>
    private void Resynchronize(in ReadOnlySpan<byte> data, ref int position, List<PostScriptToken> tokens)
    {
        int tokenEnd = PostScriptCharacters.FindTokenEnd(data, position);

        // The store operator is allowed to follow the block without a delimiter, so what sits between
        // the two is leftover data only when it cannot be an operator name at all. A byte outside
        // printable ASCII gives that away: the declared length ended inside the block's own data.
        if (ContainsNonPrintableByte(data.Slice(position, tokenEnd - position)))
        {
            _logger.LogWarning("Binary block declared length falls {ByteCount} bytes short of its data.", tokenEnd - position);
            position = tokenEnd;
        }

        int nextTokenStart = position;
        PostScriptCharacters.SkipWhitespace(data, ref nextTokenStart);

        if (!IsEntryBoundary(data, nextTokenStart) || tokens.Count < 2)
        {
            return;
        }

        // A charstring is keyed by its glyph name and a subroutine by its index, which is what tells
        // the two store operators apart: the first wraps def, the second put.
        PostScriptToken key = tokens[tokens.Count - 2];

        if (key is PostScriptLiteralName)
        {
            tokens.Add(new PostScriptExecutableName("def"));
        }
        else if (key is PostScriptInteger)
        {
            tokens.Add(new PostScriptExecutableName("put"));
        }
    }

    private static bool ContainsNonPrintableByte(in ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            if (value < 0x21 || value > 0x7E)
            {
                return true;
            }
        }

        return false;
    }

    // Where the next charstring ('/name'), the next subroutine ('dup') or the close of the dictionary
    // holding them ('end') begins -- none of which a binary block can reach before it has been stored.
    private static bool IsEntryBoundary(in ReadOnlySpan<byte> data, int position)
    {
        if (position >= data.Length)
        {
            return false;
        }

        ReadOnlySpan<byte> token = data.Slice(position, PostScriptCharacters.FindTokenEnd(data, position) - position);

        return data[position] == (byte)'/'
            || token.SequenceEqual("dup"u8)
            || token.SequenceEqual("end"u8);
    }
}
