using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// File object: a program that is read from its start to its end while it is evaluated.
/// </summary>
public sealed class PostScriptFile : PostScriptToken
{
    /// <summary>
    /// Initializes a file that is not read yet.
    /// </summary>
    /// <param name="data">The content of the file. It must not change while the file is used.</param>
    public PostScriptFile(in ReadOnlyMemory<byte> data) => Value = new PostScriptFileValue(data);

    /// <summary>
    /// Gets the index of the next byte to read. Everything before it is already read.
    /// </summary>
    public int Position => Value.Position;

    internal PostScriptFileValue Value { get; }

    /// <summary>
    /// Returns true when <paramref name="other"/> is an object of the same file.
    /// </summary>
    public override bool EqualsToken(PostScriptToken other) => other is PostScriptFile file && ReferenceEquals(Value, file.Value);

    /// <summary>
    /// Returns a hash code based on the identity of the file.
    /// </summary>
    public override int GetHashCode() => RuntimeHelpers.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => "-file-";
}
