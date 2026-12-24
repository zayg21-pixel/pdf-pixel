using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Data of a file and the position up to which it is read, shared by all file objects of the same file.
/// </summary>
internal sealed class PostScriptFileValue
{
    public PostScriptFileValue(in ReadOnlyMemory<byte> data) => Data = data;

    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>
    /// Gets or sets the index of the next byte to read.
    /// </summary>
    public int Position { get; set; }

    /// <summary>
    /// Gets or sets whether the program has closed the file. Nothing more is read from it then.
    /// </summary>
    public bool IsClosed { get; set; }

    /// <summary>
    /// Returns the data after the current position; none when the file is closed.
    /// </summary>
    public ReadOnlySpan<byte> GetRemainingData() => IsClosed ? default : Data.Span.Slice(Position);
}
