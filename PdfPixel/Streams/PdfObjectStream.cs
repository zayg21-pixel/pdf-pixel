using PdfPixel.Encryption;
using PdfPixel.Encryption.Decryption;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.IO;

namespace PdfPixel.Streams;

/// <summary>
/// Self-contained source for the raw and decoded data of a single PDF stream object.
/// </summary>
public sealed class PdfObjectStream
{
    private readonly PdfStreamDecoder _streamDecoder;
    private readonly Stream _source;
    private readonly PdfObjectStreamReference _sourceRange;
    private readonly PdfDecryptor? _decryptor;
    private readonly PdfCryptFilter _cryptFilter = PdfCryptFilter.Identity;
    private readonly PdfReference _objectReference;
    private readonly int? _decodedLength;

    /// <summary>
    /// Initializes a <see cref="PdfObjectStream"/> over the whole of <paramref name="data"/>.
    /// </summary>
    /// <param name="streamDecoder">The decoder the data is decoded with.</param>
    /// <param name="filters">The filters the data is encoded with, in the order they are decoded; empty for raw data.</param>
    /// <param name="data">The encoded data, a seekable stream read each time this one is, and never disposed by it.</param>
    public PdfObjectStream(PdfStreamDecoder streamDecoder, PdfStreamFilter[] filters, Stream data)
    {
        _streamDecoder = streamDecoder ?? throw new ArgumentNullException(nameof(streamDecoder));
        Filters = filters ?? throw new ArgumentNullException(nameof(filters));
        _source = data ?? throw new ArgumentNullException(nameof(data));
        _sourceRange = new PdfObjectStreamReference(0, data.Length, isEncrypted: false);
    }

    private PdfObjectStream(
        PdfStreamDecoder streamDecoder,
        PdfStreamFilter[] filters,
        Stream source,
        PdfObjectStreamReference sourceRange,
        PdfDecryptor? decryptor,
        PdfCryptFilter cryptFilter,
        in PdfReference objectReference,
        int? decodedLength)
    {
        _streamDecoder = streamDecoder;
        Filters = filters;
        _source = source;
        _sourceRange = sourceRange;
        _decryptor = decryptor;
        _cryptFilter = cryptFilter;
        _objectReference = objectReference;
        _decodedLength = decodedLength;
    }

    /// <summary>
    /// Gets the filter chain for this stream, each filter with its decode parameters.
    /// </summary>
    public PdfStreamFilter[] Filters { get; }

    /// <summary>
    /// Creates a <see cref="PdfObjectStream"/> from a <see cref="PdfObject"/>.
    /// </summary>
    internal static PdfObjectStream FromPdfObject(PdfObject pdfObject)
    {
        IPdfDocumentInternal document = pdfObject.Document;
        PdfStreamFilter[] filters = PdfStreamDecoder.GetStreamFilters(pdfObject.Dictionary);

        if (pdfObject.StreamInfo == null || pdfObject.Reference == null)
        {
            return new PdfObjectStream(document.StreamDecoder, filters, Stream.Null);
        }

        int? decodedLength = pdfObject.Dictionary.GetInteger(PdfTokens.DLKey);

        PdfCryptFilter cryptFilter = PdfCryptFilter.Identity;
        if (document.Decryptor != null)
        {
            cryptFilter = document.Decryptor.GetStreamCryptFilter(pdfObject.Dictionary, filters);
        }

        return new PdfObjectStream(
            document.StreamDecoder,
            filters,
            document.Stream,
            pdfObject.StreamInfo.Value,
            document.Decryptor,
            cryptFilter,
            pdfObject.Reference.Value,
            decodedLength);
    }

    /// <summary>
    /// Gets whether this stream has any content to read or decode.
    /// </summary>
    public bool HasContent => _sourceRange.Length != 0;

    /// <summary>
    /// Returns the decode parameters of the last filter, the one image samples are encoded with, or
    /// <see langword="null"/> when there is none or they are of another type.
    /// </summary>
    internal T? GetDecodeParameters<T>()
        where T : PdfDecodeParameters
    {
        if (Filters.Length == 0)
        {
            return null;
        }

        return Filters[Filters.Length - 1].GetParameters<T>();
    }

    /// <summary>
    /// Gets the raw, undecoded stream.
    /// </summary>
    public Stream GetRawStream()
    {
        if (!HasContent)
        {
            return Stream.Null;
        }

        SubrangeReadOnlyStream subrange = new(_source, _sourceRange.Offset, _sourceRange.Length, leaveOpen: true);

        if (_sourceRange.IsEncrypted && _decryptor != null)
        {
            return _decryptor.DecryptStream(subrange, _objectReference, _cryptFilter);
        }

        return subrange;
    }

    /// <summary>
    /// Decodes the stream and returns a readable, seekable <see cref="Stream"/> over the decoded bytes, held in the
    /// document's memory pool for <paramref name="category"/> until the stream is disposed (caller disposes).
    /// <paramref name="expectedLength"/> is the decoded length the caller expects, a hint for the first allocation.
    /// </summary>
    public Stream DecodeAsStream(int category, int? expectedLength = default)
        => new PdfMemoryBlockStream(DecodeAsMemory(category, expectedLength));

    /// <summary>
    /// Returns a forward-only stream over the decoded bytes, decoding them as they are read (caller disposes).
    /// </summary>
    public Stream OpenDecodedStream()
    {
        if (!HasContent)
        {
            return Stream.Null;
        }

        return _streamDecoder.DecodeContentAsStream(GetRawStream(), Filters);
    }

    /// <summary>
    /// Decodes the stream into a block of the document's memory pool rented for <paramref name="category"/>, as long
    /// as the decoded bytes (caller disposes). <paramref name="expectedLength"/> is the decoded length the caller
    /// expects, a hint for the first allocation; without it the stream's /DL is used. Image data already in memory is
    /// returned without a copy, valid until its stream is disposed.
    /// </summary>
    public PdfMemoryBlock DecodeAsMemory(int category, int? expectedLength = default, IPdfExecutionObserver? observer = default)
    {
        if (!HasContent)
        {
            return _streamDecoder.MemoryPool.Rent(0, category);
        }

        // Image data that is a whole stream in memory needs no decoding here, and so no copy.
        if (_source is PdfMemoryBlockStream memoryStream
            && _sourceRange.Length == memoryStream.Length
            && Filters.Length == 1
            && PdfStreamDecoder.IsImageFilter(Filters[0].Filter))
        {
            return memoryStream.Block;
        }

        using Stream rawStream = GetRawStream();

        return _streamDecoder.DecodeContentStream(rawStream, GetInitialLength(expectedLength), Filters, category, observer);
    }

    /// <summary>
    /// Decodes the stream and returns the decoded bytes as a string. They are decoded in the document's memory pool for
    /// <paramref name="category"/>.
    /// </summary>
    public PdfString DecodeAsString(int category)
    {
        // TODO: [LOW] read a large text without copies: now there is the decoded block, this string and the one decoded from it.
        using PdfMemoryBlock block = DecodeAsMemory(category);
        return new PdfString(block.Span.ToArray());
    }

    /// <summary>
    /// Decodes the stream, appending the decoded bytes to <paramref name="writer"/>.
    /// </summary>
    internal void DecodeInto(PdfMemoryBlockWriter writer, IPdfExecutionObserver? observer)
    {
        if (HasContent)
        {
            _streamDecoder.DecodeContentStream(GetRawStream(), Filters, writer, observer);
        }
    }

    /// <summary>
    /// Returns the length the decoded bytes are first allocated at: <paramref name="expectedLength"/>, else the stream's
    /// /DL, else the raw length.
    /// </summary>
    internal int GetInitialLength(int? expectedLength)
    {
        if (expectedLength != null && expectedLength.Value > 0)
        {
            return expectedLength.Value;
        }

        if (_decodedLength != null && _decodedLength.Value > 0)
        {
            return _decodedLength.Value;
        }

        return (int)Math.Min(_sourceRange.Length, int.MaxValue);
    }
}
