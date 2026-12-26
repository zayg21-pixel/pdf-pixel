using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Parsing;

internal partial struct PdfParser
{
    /// <summary>
    /// Reads the next token of a content stream. Numbers, booleans, null and operators are read by value; names, strings,
    /// arrays and dictionaries are only measured and held as their extent, for <see cref="ReadContentValue"/> to parse when an
    /// operator needs them. An inline image is read as two operands of its EI operator, the extent of its entries and the
    /// extent of its data (<see cref="ReadInlineImage"/>); its BI and ID operators are not returned.
    /// </summary>
    /// <param name="value">The token read.</param>
    /// <returns>False at the end of the content stream.</returns>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public bool TryReadContentStreamValue(out PdfContentStreamValue value)
    {
        if (_pendingInlineImageData != null)
        {
            value = _pendingInlineImageData.Value;
            _pendingInlineImageData = null;
            return true;
        }

        while (true)
        {
            SkipWhitespacesAndComments();
            int start = _index;
            PdfTokenType tokenType = ReadToken();

            switch (tokenType)
            {
                case PdfTokenType.Number:
                case PdfTokenType.Name:
                case PdfTokenType.String:
                case PdfTokenType.HexString:
                case PdfTokenType.ArrayStart:
                case PdfTokenType.DictionaryStart:
                {
                    value = ReadOperand(tokenType, start);
                    return true;
                }
                case PdfTokenType.Operator:
                {
                    value = ReadOperatorValue();

                    if (value.Kind == PdfContentStreamValueKind.Operator && value.GetOperator() == PdfOperator.BeginInlineImage)
                    {
                        value = ReadInlineImage(_index);
                    }

                    return true;
                }
                case PdfTokenType.InlineStreamStart:
                {
                    // ID without BI: an inline image without entries.
                    Position = start;
                    value = ReadInlineImage(start);
                    return true;
                }
                case PdfTokenType.ContextEnd:
                {
                    value = default;
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Reads the number, name, string, array or dictionary of <paramref name="tokenType"/> that starts at
    /// <paramref name="start"/>, the number by value, the others as their extent.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PdfContentStreamValue ReadOperand(PdfTokenType tokenType, int start)
    {
        switch (tokenType)
        {
            case PdfTokenType.Number:
            {
                if (ReadRawNumber(out long integerValue, out float realValue))
                {
                    return new PdfContentStreamValue(PdfContentStreamValueKind.Integer, PdfIntegerValue.ToInteger(integerValue));
                }
                else
                {
                    return new PdfContentStreamValue(PdfContentStreamValueKind.Real, Unsafe.As<float, int>(ref realValue));
                }
            }
            case PdfTokenType.Name:
            {
                SkipRegularCharacters();
                break;
            }
            case PdfTokenType.String:
            {
                SkipString();
                break;
            }
            case PdfTokenType.HexString:
            {
                SkipHexString();
                break;
            }
            case PdfTokenType.ArrayStart:
            case PdfTokenType.DictionaryStart:
            {
                SkipCollection();
                break;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(tokenType), tokenType, "The token is not an operand.");
            }
        }

        return new PdfContentStreamValue(PdfContentStreamValueKind.Value, start, _index - start);
    }

    /// <summary>
    /// Reads an inline image from <paramref name="entriesStart"/>, right after its BI operator: returns the extent of its
    /// entries, up to its ID operator, and keeps the extent of its data to return next, leaving the parser on its EI operator.
    /// The data ends where its entries say (<see cref="PdfInlineImageEntries"/>, <see cref="PdfInlineImageDataScanner"/>);
    /// data whose end is not found runs to the end of the stream. When an operator other than ID ends the entries, the image
    /// has no data and the parser is left on that operator.
    /// </summary>
    private PdfContentStreamValue ReadInlineImage(int entriesStart)
    {
        while (true)
        {
            SkipWhitespacesAndComments();
            int start = _index;
            PdfTokenType tokenType = ReadToken();

            switch (tokenType)
            {
                case PdfTokenType.InlineStreamStart:
                {
                    PdfContentStreamValue entries = new(PdfContentStreamValueKind.InlineImageEntries, entriesStart, start - entriesStart);
                    ReadInlineImageData(entries);
                    return entries;
                }
                case PdfTokenType.ContextEnd:
                {
                    return new PdfContentStreamValue(PdfContentStreamValueKind.InlineImageEntries, entriesStart, start - entriesStart);
                }
                case PdfTokenType.Operator:
                {
                    if (ReadOperatorValue().Kind == PdfContentStreamValueKind.Operator)
                    {
                        Position = start;
                        return new PdfContentStreamValue(PdfContentStreamValueKind.InlineImageEntries, entriesStart, start - entriesStart);
                    }

                    break;
                }
                case PdfTokenType.Number:
                case PdfTokenType.Name:
                case PdfTokenType.String:
                case PdfTokenType.HexString:
                case PdfTokenType.ArrayStart:
                case PdfTokenType.DictionaryStart:
                {
                    ReadOperand(tokenType, start);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Finds the data of the inline image of <paramref name="entries"/> right after its ID operator, keeps its extent to
    /// return next and moves the parser to its EI operator, or, when its end is not found, to the end of the stream.
    /// </summary>
    private void ReadInlineImageData(in PdfContentStreamValue entries)
    {
        PdfInlineImageEntries imageEntries = new(_parseContext, entries);
        int dataSearchStart = _index;
        ReadOnlySpan<byte> content = _parseContext.Slice(dataSearchStart, _parseContext.Length - dataSearchStart);
        PdfFilterType? firstFilter = imageEntries.GetFirstFilter(_parseContext);
        int? rawDataLength = imageEntries.GetRawDataLength(_parseContext);

        if (PdfInlineImageDataScanner.TryFindData(content, firstFilter, rawDataLength, out int dataStart, out int dataEnd, out int operatorStart))
        {
            _pendingInlineImageData = new PdfContentStreamValue(PdfContentStreamValueKind.InlineImageData, dataSearchStart + dataStart, dataEnd - dataStart);
            Position = dataSearchStart + operatorStart;
        }
        else
        {
            _pendingInlineImageData = new PdfContentStreamValue(PdfContentStreamValueKind.InlineImageData, dataSearchStart + dataStart, content.Length - dataStart);
            Position = _parseContext.Length;
        }
    }

    /// <summary>
    /// Parses the name, string, array or dictionary of the content stream <paramref name="context"/> reads
    /// in the <paramref name="length"/> bytes at <paramref name="start"/>.
    /// </summary>
    /// <returns>The value, or null when the bytes hold none.</returns>
    public static PdfValue? ReadContentValue(in PdfParseContext context, int start, int length)
    {
        IPdfDocumentInternal document = context.Document
            ?? throw new InvalidOperationException("Content stream values are parsed only from a content stream context.");
        ReadOnlySpan<byte> data = context.Slice(start, length);

        // Names, the most common operands, need no parser unless they hold #-escapes.
        if (data.Length > 0 && data[0] == ForwardSlash && data.IndexOf((byte)'#') < 0)
        {
            return new PdfNameValue(new PdfString(data.Slice(1).ToArray()));
        }

        PdfParser parser = new(new PdfParseContext(data, document), document, PdfParserMode.ContentStream);

        return parser.ReadNextValue();
    }

    /// <summary>
    /// Reads an operator token the way <see cref="ReadOperator"/> does, as a boolean, null or operator token.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PdfContentStreamValue ReadOperatorValue()
    {
        ulong packedToken = 0;
        int length = 0;

        while (!IsAtEnd)
        {
            byte currentByte = PeekByte();
            if (IsTokenTerminator(currentByte))
            {
                break;
            }

            Advance(1);
            if (length < MaxKeywordLength)
            {
                packedToken |= (ulong)currentByte << (length * 8);
            }

            length++;
        }

        if (length <= MaxKeywordLength)
        {
            if (packedToken == TrueToken)
            {
                return new PdfContentStreamValue(PdfContentStreamValueKind.Boolean, 1);
            }
            else if (packedToken == FalseToken)
            {
                return new PdfContentStreamValue(PdfContentStreamValueKind.Boolean, 0);
            }
            else if (packedToken == NullToken)
            {
                return new PdfContentStreamValue(PdfContentStreamValueKind.Null, 0);
            }
        }

        PdfOperator contentOperator = (length <= MaxOperatorLength) ? (PdfOperator)packedToken : PdfOperator.Unknown;

        return new PdfContentStreamValue(PdfContentStreamValueKind.Operator, (int)contentOperator);
    }
}
