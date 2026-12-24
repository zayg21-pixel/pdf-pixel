using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Parsing;

/// <summary>
/// Parser for compressed PDF object streams (ObjStm) introduced in PDF 1.5.
/// Responsible for enumerating object streams and materializing the contained indirect objects.
/// Also provides lazy single-object extraction support used by the general object parser.
/// </summary>
internal sealed class PdfObjectStreamParser : IDisposable
{
    private readonly ILogger<PdfObjectStreamParser> _logger;
    private readonly IPdfDocumentInternal _pdfDocument;

    /// <summary>
    /// Cache of container object number -> everything a compressed object needs from its container.
    /// The container object is read once to build the entry and is not held afterwards.
    /// </summary>
    private readonly Dictionary<uint, ObjectStreamContent> _containers = [];

    /// <summary>
    /// Create a new object stream parser bound to a PDF document.
    /// </summary>
    /// <param name="document">Owning <see cref="PdfDocument"/> that provides access to objects and logging.</param>
    public PdfObjectStreamParser(IPdfDocumentInternal document)
    {
        _pdfDocument = document ?? throw new ArgumentNullException(nameof(document));
        _logger = document.LoggerFactory.CreateLogger<PdfObjectStreamParser>();
    }

    /// <summary>
    /// Lazily parse a single compressed indirect object using its <see cref="PdfObjectInfo"/> metadata.
    /// Reads the containing object stream on first access.
    /// </summary>
    /// <param name="reference">Reference the index holds this entry under.</param>
    /// <param name="info">Compressed object index info.</param>
    /// <returns>Materialized <see cref="PdfObject"/> or null if unavailable.</returns>
    public PdfObject? ParseSingleCompressed(in PdfReference reference, PdfObjectInfo info)
    {
        if (info.ObjectStreamNumber == null || info.ObjectStreamIndex == null)
        {
            return null;
        }

        uint containerObjectNumber = info.ObjectStreamNumber.Value;

        if (!_containers.TryGetValue(containerObjectNumber, out ObjectStreamContent? container))
        {
            container = LoadContainer(containerObjectNumber);
            if (container == null)
            {
                return null;
            }

            _containers[containerObjectNumber] = container;
        }

        int objectIndex = info.ObjectStreamIndex.Value;
        if (objectIndex >= container.Entries.Length || container.Entries[objectIndex].ObjectNumber != reference.ObjectNumber)
        {
            _logger.LogWarning(
                "Xref index {Index} in object stream {ObjectStream} does not hold object {Reference}; looking it up by its object number.",
                objectIndex,
                containerObjectNumber,
                reference);

            int? foundIndex = container.FindIndex(reference.ObjectNumber);
            if (foundIndex == null)
            {
                return null;
            }

            objectIndex = foundIndex.Value;
        }

        ReadOnlySpan<byte> span = container.Decoded;
        int objectStart = container.FirstOffset + container.Entries[objectIndex].RelativeOffset;
        if (objectStart < 0 || objectStart >= span.Length)
        {
            return null;
        }

        int objectEnd = span.Length;
        // Find next object's relative offset (same container) with a higher index.
        int targetNextIndex = objectIndex + 1;

        if (targetNextIndex < container.Entries.Length)
        {
            int candidate = container.FirstOffset + container.Entries[targetNextIndex].RelativeOffset;
            if (candidate > objectStart && candidate <= span.Length)
            {
                objectEnd = candidate;
            }
        }

        int length = objectEnd - objectStart;
        if (length <= 0)
        {
            return null;
        }

        // Slice directly without copying the entire decoded buffer.
        ReadOnlySpan<byte> slice = span.Slice(objectStart, length);
        PdfParseContext context = new(slice);
        // Use new PdfParser struct for value parsing (handles whitespace/comments internally).
        PdfParser parser = new(context, _pdfDocument, PdfParserMode.ObjectStream);
        PdfValue? value = parser.ReadNextValue();
        if (value == null)
        {
            return null;
        }

        PdfObject pdfObject = new(reference, _pdfDocument, value);
        return pdfObject;
    }

    /// <summary>
    /// Reads a container object stream once: decodes it, takes the object count and first offset from
    /// its dictionary, and indexes the header's relative offsets. Returns null when the container is
    /// missing or malformed.
    /// </summary>
    private ObjectStreamContent? LoadContainer(uint containerObjectNumber)
    {
        PdfReference containerReference = new(containerObjectNumber, 0);
        PdfObject? containerObject = _pdfDocument.ObjectCache.GetObject(containerReference);
        if (containerObject == null || containerObject.Dictionary == null)
        {
            return null;
        }

        PdfMemoryBlock decodedBlock = containerObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.ObjectStreams);

        try
        {
            ObjectStreamContent? content = ReadContainer(containerObject, decodedBlock);

            if (content == null)
            {
                decodedBlock.Dispose();
            }

            return content;
        }
        catch
        {
            decodedBlock.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Indexes the header of the container decoded into <paramref name="decodedBlock"/>, which the returned content
    /// owns; returns null when the container is malformed.
    /// </summary>
    private ObjectStreamContent? ReadContainer(PdfObject containerObject, in PdfMemoryBlock decodedBlock)
    {
        ReadOnlySpan<byte> decoded = decodedBlock.Span;
        if (decoded.IsEmpty || containerObject.Dictionary == null)
        {
            return null;
        }

        int objectCount = containerObject.Dictionary.GetIntegerOrDefault(PdfTokens.NKey);
        int firstOffset = containerObject.Dictionary.GetIntegerOrDefault(PdfTokens.FirstKey);
        if (objectCount <= 0 || firstOffset < 0 || firstOffset > decoded.Length)
        {
            return null;
        }

        // Header slice without copying.
        ReadOnlySpan<byte> header = decoded.Slice(0, firstOffset);
        PdfParseContext headerContext = new(header);
        // Unified parsing via PdfParser for header: sequence of objectNumber relativeOffset pairs.
        PdfParser headerParser = new(headerContext, _pdfDocument, PdfParserMode.ObjectStream);

        var entries = new ObjectStreamEntry[objectCount];
        int parsedCount = 0;

        for (int index = 0; index < objectCount; index++)
        {
            int? objectNumberValue = headerParser.ReadNextValue().AsInteger();
            if (objectNumberValue == null)
            {
                break;
            }

            int? offsetValue = headerParser.ReadNextValue().AsInteger();
            if (offsetValue == null)
            {
                break;
            }

            entries[index] = new ObjectStreamEntry((uint)objectNumberValue.Value, offsetValue.Value);
            parsedCount = index + 1;
        }

        // A header that stopped short leaves a shorter array, so its length is what says which indexes
        // are present rather than a placeholder offset standing in for a missing one.
        if (parsedCount < objectCount)
        {
            Array.Resize(ref entries, parsedCount);
        }

        return new ObjectStreamContent(decodedBlock, firstOffset, entries);
    }

    /// <summary>
    /// One pair of the container's header.
    /// </summary>
    private readonly struct ObjectStreamEntry
    {
        public ObjectStreamEntry(uint objectNumber, int relativeOffset)
        {
            ObjectNumber = objectNumber;
            RelativeOffset = relativeOffset;
        }

        /// <summary>
        /// Object number of the contained object.
        /// </summary>
        public uint ObjectNumber { get; }

        /// <summary>
        /// Byte offset of the contained object, relative to the first one.
        /// </summary>
        public int RelativeOffset { get; }
    }

    /// <summary>
    /// What a compressed object needs from the object stream containing it.
    /// </summary>
    private sealed class ObjectStreamContent : IDisposable
    {
        private readonly PdfMemoryBlock _decodedBlock;

        public ObjectStreamContent(in PdfMemoryBlock decodedBlock, int firstOffset, ObjectStreamEntry[] entries)
        {
            _decodedBlock = decodedBlock;
            FirstOffset = firstOffset;
            Entries = entries;
        }

        /// <summary>
        /// Decoded container stream bytes.
        /// </summary>
        public ReadOnlySpan<byte> Decoded => _decodedBlock.Span;

        /// <summary>
        /// Byte offset of the first contained object, from the container's /First entry.
        /// </summary>
        public int FirstOffset { get; }

        /// <summary>
        /// Entry of each contained object, indexed by its position in the container.
        /// </summary>
        public ObjectStreamEntry[] Entries { get; }

        /// <summary>
        /// Returns the position of an object in the container, or null when the container does not hold it.
        /// </summary>
        public int? FindIndex(uint objectNumber)
        {
            for (int index = 0; index < Entries.Length; index++)
            {
                if (Entries[index].ObjectNumber == objectNumber)
                {
                    return index;
                }
            }

            return null;
        }

        /// <inheritdoc />
        public void Dispose() => _decodedBlock.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (ObjectStreamContent container in _containers.Values)
        {
            container.Dispose();
        }

        _containers.Clear();
    }
}
