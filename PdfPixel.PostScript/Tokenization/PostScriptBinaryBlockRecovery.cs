using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Finds errors after the binary data of charstrings and subroutines in Type 1 font programs.
/// </summary>
internal static class PostScriptBinaryBlockRecovery
{
    /// <summary>
    /// Skips the rest of a block whose declared length falls short of its data.
    /// </summary>
    /// <remarks>
    /// Recovery case for invalid fonts whose blocks are longer than their declared lengths, for example because
    /// the binary data was converted as if it were text. The rest of the block is then where the store operator
    /// belongs, and has to be skipped for the block to be stored.
    /// </remarks>
    /// <returns>The number of skipped bytes.</returns>
    public static int SkipLeftoverData(PostScriptFileValue file)
    {
        ReadOnlySpan<byte> data = file.GetRemainingData().Span;
        int tokenEnd = PostScriptCharacters.FindTokenEnd(data, 0);

        // The store operator is allowed to follow the block without a delimiter, so what sits between
        // the two is leftover data only when it cannot be an operator name at all. A byte outside
        // printable ASCII gives that away: the declared length ended inside the block's own data.
        if (!ContainsNonPrintableByte(data.Slice(0, tokenEnd)))
        {
            return 0;
        }

        file.Position += tokenEnd;
        return tokenEnd;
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
        ReadOnlySpan<byte> data = file.GetRemainingData().Span;
        int position = 0;
        PostScriptCharacters.SkipWhitespace(data, ref position);

        return IsEntryBoundary(data, position);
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
