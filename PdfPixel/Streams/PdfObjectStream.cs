using PdfPixel.Encryption;
using PdfPixel.Encryption.Decryption;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Streams;

/// <summary>
/// Self-contained source for the raw and decoded data of a single PDF stream object.
/// </summary>
public sealed class PdfObjectStream
{
    private readonly PdfStreamDecoder _streamDecoder;
    private readonly byte[]? _inlineData;
    private readonly PdfObjectStreamReference? _streamReference;
    private readonly Stream? _documentStream;
    private readonly PdfDecryptor? _decryptor;
    private readonly PdfCryptFilter _cryptFilter = PdfCryptFilter.Identity;
    private readonly PdfReference _objectReference;
    private readonly int? _decodedLength;

    private PdfObjectStream(
        PdfStreamDecoder streamDecoder,
        List<PdfStreamFilter> filters,
        byte[]? inlineData,
        int? decodedLength)
    {
        _streamDecoder = streamDecoder;
        Filters = filters;
        _inlineData = inlineData;
        _decodedLength = decodedLength;
    }

    private PdfObjectStream(
        PdfStreamDecoder streamDecoder,
        List<PdfStreamFilter> filters,
        PdfObjectStreamReference streamReference,
        Stream documentStream,
        PdfDecryptor? decryptor,
        PdfCryptFilter cryptFilter,
        in PdfReference objectReference,
        int? decodedLength)
    {
        _streamDecoder = streamDecoder;
        Filters = filters;
        _decodedLength = decodedLength;
        _streamReference = streamReference;
        _documentStream = documentStream;
        _decryptor = decryptor;
        _cryptFilter = cryptFilter;
        _objectReference = objectReference;
    }

    /// <summary>
    /// Gets the filter chain for this stream, each filter with its decode parameters.
    /// </summary>
    public IReadOnlyList<PdfStreamFilter> Filters { get; }

    /// <summary>
    /// Creates a <see cref="PdfObjectStream"/> over the data of an inline image, encoded with <paramref name="filters"/>.
    /// </summary>
    internal static PdfObjectStream FromInlineData(IPdfDocumentInternal document, List<PdfStreamFilter> filters, byte[] inlineData)
        => new(document.StreamDecoder, filters, inlineData, decodedLength: null);

    /// <summary>
    /// Creates a <see cref="PdfObjectStream"/> from a <see cref="PdfObject"/>.
    /// </summary>
    internal static PdfObjectStream FromPdfObject(PdfObject pdfObject)
    {
        IPdfDocumentInternal document = pdfObject.Document;
        List<PdfStreamFilter> filters = PdfStreamDecoder.GetStreamFilters(pdfObject.Dictionary);
        int? decodedLength = pdfObject.Dictionary.GetInteger(PdfTokens.DLKey);

        PdfCryptFilter cryptFilter = PdfCryptFilter.Identity;
        if (document.Decryptor != null)
        {
            cryptFilter = document.Decryptor.GetStreamCryptFilter(pdfObject.Dictionary, filters);
        }

        if (pdfObject.StreamInfo.HasValue && pdfObject.Reference != null)
        {
            return new PdfObjectStream(
                document.StreamDecoder,
                filters,
                pdfObject.StreamInfo.Value,
                document.Stream,
                document.Decryptor,
                cryptFilter,
                pdfObject.Reference.Value,
                decodedLength);
        }

        return new PdfObjectStream(
            document.StreamDecoder,
            filters,
            inlineData: null,
            decodedLength);
    }

    /// <summary>
    /// Gets whether this stream has any content to read or decode.
    /// </summary>
    public bool HasContent
    {
        get
        {
            return (_inlineData != null && _inlineData.Length != 0)
                ||(_streamReference.HasValue && _streamReference.Value.Length != 0 && _documentStream != null);
        }
    }

    /// <summary>
    /// Gets the raw, undecoded stream.
    /// </summary>
    public Stream GetRawStream()
    {
        if (_inlineData != null)
        {
            return new MemoryStream(_inlineData, writable: false);
        }

        if (!_streamReference.HasValue || _streamReference.Value.Length == 0 || _documentStream == null)
        {
            return Stream.Null;
        }

        PdfObjectStreamReference streamReference = _streamReference.Value;
        SubrangeReadOnlyStream subrange = new(_documentStream, streamReference.Offset, streamReference.Length, leaveOpen: true);

        if (streamReference.IsEncrypted && _decryptor != null)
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
    /// expects, a hint for the first allocation; without it the stream's /DL is used.
    /// </summary>
    public PdfMemoryBlock DecodeAsMemory(int category, int? expectedLength = default, IPdfExecutionObserver? observer = default)
    {
        if (!HasContent)
        {
            return _streamDecoder.MemoryPool.Rent(0, category);
        }

        using Stream rawStream = GetRawStream();

        return _streamDecoder.DecodeContentStream(rawStream, GetInitialLength(expectedLength), Filters, category, observer);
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

    private long GetRawLength() => (_inlineData != null) ? _inlineData.Length : _streamReference.GetValueOrDefault().Length;

    /// <summary>
    /// Returns the length the decoded bytes are first allocated at: <paramref name="expectedLength"/>, else the stream's
    /// /DL, else the raw length.
    /// </summary>
    private int GetInitialLength(int? expectedLength)
    {
        if (expectedLength != null && expectedLength.Value > 0)
        {
            return expectedLength.Value;
        }

        if (_decodedLength != null && _decodedLength.Value > 0)
        {
            return _decodedLength.Value;
        }

        return (int)Math.Min(GetRawLength(), int.MaxValue);
    }
}
