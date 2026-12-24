using System;

namespace PdfPixel.PostScript;

/// <summary>
/// The standard output file of the programs an evaluator runs.
/// </summary>
public interface IPostScriptOutput
{
    /// <summary>
    /// Writes bytes. They are text or binary data, as the program chooses; the end of a line is a line feed.
    /// </summary>
    /// <param name="data">The bytes, valid only during the call.</param>
    void Write(in ReadOnlySpan<byte> data);

    /// <summary>
    /// Delivers everything written so far, when the output is buffered.
    /// </summary>
    void Flush();
}
