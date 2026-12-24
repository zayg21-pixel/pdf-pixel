using System.Collections.Generic;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Bytes of a string. They keep later changes when the value is restored.
/// </summary>
public sealed class PostScriptStringValue : PostScriptValue
{
    /// <summary>
    /// Initializes the value with its bytes.
    /// </summary>
    /// <param name="data">The bytes, not copied.</param>
    public PostScriptStringValue(byte[] data) => Data = data;

    /// <summary>
    /// Gets the bytes.
    /// </summary>
    public byte[] Data { get; }

    /// <inheritdoc />
    public override IEnumerable<PostScriptToken> Children => [];

    /// <inheritdoc />
    public override PostScriptValue Clone() => this;

    /// <inheritdoc />
    public override void Restore(PostScriptValue saved)
    {
        // The contents of strings are the only values restore leaves as they are.
    }
}
