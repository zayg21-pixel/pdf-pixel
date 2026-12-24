using Microsoft.Extensions.Logging;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Reads the binary data of charstrings and subroutines in Type 1 font programs.
/// </summary>
internal sealed class PostScriptBinaryBlockReader
{
    private readonly ILogger _logger;

    public PostScriptBinaryBlockReader(ILogger logger) => _logger = logger;

    public static bool IsBlockOperator(PostScriptToken token) => token is PostScriptExecutableName { Name.Text: "RD" or "-|" };

    /// <summary>
    /// Reads the data after the operator and the white space character that ends it.
    /// </summary>
    /// <returns>The data; null when the file does not hold that many bytes.</returns>
    public byte[]? Read(PostScriptFileValue file, int byteCount)
    {
        ReadOnlySpan<byte> data = file.Data.Span;

        if (byteCount < 0 || byteCount > data.Length - file.Position)
        {
            _logger.LogWarning("Binary block length out of range: {ByteCount}", byteCount);
            return null;
        }

        byte[] block = data.Slice(file.Position, byteCount).ToArray();
        file.Position += byteCount;
        SkipLeftoverData(file);

        return block;
    }

    /// <summary>
    /// Returns whether the next entry follows the block at once. A single operator that stores the block
    /// (<c>ND</c> or <c>|-</c> for a charstring, <c>NP</c> or <c>|</c> for a subroutine) belongs between them.
    /// </summary>
    /// <remarks>
    /// Recovery case for invalid fonts that leave out the operator that stores the block.
    /// </remarks>
    public static bool IsStoreOperatorMissing(PostScriptFileValue file)
    {
        ReadOnlySpan<byte> data = file.Data.Span;
        int position = file.Position;
        PostScriptCharacters.SkipWhitespace(data, ref position);

        return IsEntryBoundary(data, position);
    }

    // Recovery case for invalid fonts whose blocks are longer than their declared lengths, for example because
    // the binary data was converted as if it were text. The rest of the block is then where the store operator
    // belongs, and has to be skipped for the block to be stored.
    private void SkipLeftoverData(PostScriptFileValue file)
    {
        ReadOnlySpan<byte> data = file.Data.Span;
        int tokenEnd = PostScriptCharacters.FindTokenEnd(data, file.Position);

        // The store operator is allowed to follow the block without a delimiter, so what sits between
        // the two is leftover data only when it cannot be an operator name at all. A byte outside
        // printable ASCII gives that away: the declared length ended inside the block's own data.
        if (ContainsNonPrintableByte(data.Slice(file.Position, tokenEnd - file.Position)))
        {
            _logger.LogWarning("Binary block declared length falls {ByteCount} bytes short of its data.", tokenEnd - file.Position);
            file.Position = tokenEnd;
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
