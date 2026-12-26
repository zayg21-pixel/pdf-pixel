using PdfPixel.Objects;
using System;

namespace PdfPixel.Parsing;

/// <summary>
/// Data of one memory block to parse, and the document it belongs to.
/// </summary>
internal readonly ref struct PdfParseContext
{
    private readonly ReadOnlySpan<byte> _data;

    /// <summary>
    /// Construct context over <paramref name="data"/>.
    /// </summary>
    /// <param name="data">The data to parse.</param>
    public PdfParseContext(in ReadOnlySpan<byte> data) => _data = data;

    /// <summary>
    /// Construct a content stream context over <paramref name="data"/>: a whole content stream, or an extent of one such as
    /// a single value or the entries of an inline image.
    /// </summary>
    /// <param name="data">The data to parse.</param>
    /// <param name="document">Document the content stream belongs to, which its values are parsed for.</param>
    internal PdfParseContext(in ReadOnlySpan<byte> data, IPdfDocumentInternal document)
    {
        _data = data;
        Document = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>
    /// Document of the content stream the context reads, which its names, strings, arrays, dictionaries and inline images
    /// are parsed for; <see langword="null"/> for a context that does not read a content stream.
    /// </summary>
    internal IPdfDocumentInternal? Document { get; }

    /// <summary>
    /// Length of the data in bytes.
    /// </summary>
    public int Length => _data.Length;

    /// <summary>
    /// Get the bytes of the data in the given range.
    /// </summary>
    /// <param name="start">Absolute position of the first byte.</param>
    /// <param name="length">Number of bytes.</param>
    /// <returns>The bytes in the range.</returns>
    internal ReadOnlySpan<byte> Slice(int start, int length) => _data.Slice(start, length);

    /// <inheritdoc/>
    public override string ToString() => PdfEncodingExtensions.PdfDefault.GetString(_data);
}
