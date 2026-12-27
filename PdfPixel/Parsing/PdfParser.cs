using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace PdfPixel.Parsing;

#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct PdfParser
#pragma warning restore RCS1019 // Order modifiers
{
    // Literal tokens packed little-endian
    private const ulong TrueToken = 't' | ('r' << 8) | ('u' << 16) | ((ulong)'e' << 24);
    private const ulong FalseToken = 'f' | ('a' << 8) | ('l' << 16) | ((ulong)'s' << 24) | ((ulong)'e' << 32);
    private const ulong NullToken = 'n' | ('u' << 8) | ('l' << 16) | ((ulong)'l' << 24);

    private const int MaxOperatorLength = 3;
    private const int MaxKeywordLength = sizeof(ulong);

    private readonly ReadOnlySpan<double> inversePowersOf10 =
    [
        1.0,
        0.1,
        0.01,
        0.001,
        0.0001,
        0.00001,
        0.000001,
        0.0000001,
        0.00000001,
        0.000000001
    ];

    private readonly PdfValueList<byte> _localBuffer = new();
    private readonly List<PdfValue> _values = [];
    private readonly Stack<CollectionFrame> _frames = [];
    private readonly PdfParseContext _parseContext;
    private readonly Stream? _stream;
    private readonly IPdfDocumentInternal _document;
    private readonly bool _useOperators;
    private readonly bool _allowReferences;
    private readonly bool _decrypt;
    private readonly long _length;

    // Bytes to read: all of the data in memory, or the loaded part of the file, which starts at _bufferStart.
    private ReadOnlySpan<byte> _buffer;
    private long _bufferStart;
    private int _index;
    private byte[]? _streamBuffer;

    private PdfReference? _currentReference;
    private PdfContentStreamValue? _pendingInlineImageData;

    public PdfParser(in PdfParseContext parseContext, IPdfDocumentInternal document, PdfParserMode mode)
    {
        _parseContext = parseContext;
        _buffer = parseContext.Slice(0, parseContext.Length);
        _length = parseContext.Length;
        _document = document;
        _useOperators = mode == PdfParserMode.ContentStream;
        _allowReferences = mode != PdfParserMode.ContentStream;
        _decrypt = mode == PdfParserMode.IndirectObject;
    }

    public PdfParser(Stream stream, IPdfDocumentInternal document, PdfParserMode mode)
    {
        _stream = stream;
        _length = stream.Length;
        _document = document;
        _useOperators = mode == PdfParserMode.ContentStream;
        _allowReferences = mode != PdfParserMode.ContentStream;
        _decrypt = mode == PdfParserMode.IndirectObject;
    }

    /// <summary>
    /// Current absolute byte position within the underlying data.
    /// Setting this advances or rewinds the parser to a new location (bounds clamped to the data length).
    /// </summary>
    public long Position
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _bufferStart + _index;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => SetPosition(value);
    }

    /// <summary>
    /// Total length of the underlying data in bytes.
    /// </summary>
    public long Length => _length;

    /// <summary>
    /// True if the parser has reached the end of the underlying data.
    /// </summary>
    public bool IsAtEnd
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _index >= _buffer.Length && Position >= _length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public PdfValue? ReadNextValue()
    {
        List<PdfValue> values = _values;
        Stack<CollectionFrame> frames = _frames;
        values.Clear();
        frames.Clear();

        while (!IsAtEnd)
        {
            // Skip leading whitespace/comments before each token.
            SkipWhitespacesAndComments();

            PdfTokenType token = ReadToken();
            switch (token)
            {
                case PdfTokenType.HexString:
                {
                    PdfValue hexValue = ReadHexString();
                    values.Add(hexValue);
                    break;
                }
                case PdfTokenType.String:
                {
                    PdfValue strValue = ReadString();
                    values.Add(strValue);
                    break;
                }
                case PdfTokenType.Name:
                {
                    PdfValue nameValue = ReadName();
                    values.Add(nameValue);
                    break;
                }
                case PdfTokenType.Operator:
                {
                    PdfValue opValue = ReadOperator();
                    values.Add(opValue);
                    break;
                }
                case PdfTokenType.Number:
                {
                    PdfValue numberValue = ReadNumber();
                    values.Add(numberValue);
                    break;
                }
                case PdfTokenType.ArrayStart:
                {
                    frames.Push(new CollectionFrame(PdfTokenType.ArrayStart, values.Count));
                    break;
                }
                case PdfTokenType.ArrayEnd:
                {
                    HandleArrayEnd(values, frames);
                    break;
                }
                case PdfTokenType.DictionaryStart:
                {
                    frames.Push(new CollectionFrame(PdfTokenType.DictionaryStart, values.Count));
                    break;
                }
                case PdfTokenType.DictionaryEnd:
                {
                    HandleDictionaryEnd(values, frames);
                    break;
                }
                case PdfTokenType.Reference:
                {
                    if (values.Count >= 2)
                    {
                        int? generation = values[values.Count - 1].AsInteger();
                        int? objectNumber = values[values.Count - 2].AsInteger();

                        // Without two numeric operands this is not a reference; leave the values in place.
                        if (generation != null && objectNumber != null)
                        {
                            values.RemoveRange(values.Count - 2, 2);

                            // Invalid object identifier (7.3.10): the null object.
                            if (objectNumber.Value > 0 && generation.Value >= 0)
                            {
                                values.Add(new PdfReferenceValue(new PdfReference((uint)objectNumber.Value, generation.Value)));
                            }
                            else
                            {
                                values.Add(PdfNullValue.Instance);
                            }
                        }
                    }

                    break;
                }
                case PdfTokenType.InlineStreamStart:
                {
                    // Inline images are read only by TryReadContentStreamValue; no value holds one.
                    return null;
                }
            }

            if (frames.Count == 0 && values.Count > 0)
            {
                return values[values.Count - 1];
            }
        }

        // End of parsing context. Return last fully materialized top-level value if present.
        if (frames.Count == 0 && values.Count > 0)
        {
            return values[values.Count - 1];
        }

        return null;
    }

    // Frame describing an open collection (array or dictionary) with start index in the value list.
    // Stores the originating opening token type so we can validate matching closing tokens.
    private struct CollectionFrame
    {
        public PdfTokenType FrameToken;
        public int StartIndex;

        public CollectionFrame(PdfTokenType frameToken, int startIndex)
        {
            FrameToken = frameToken;
            StartIndex = startIndex;
        }
    }
}
