using System.Runtime.CompilerServices;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Parsing;

internal partial struct PdfParser
{
    /// <summary>
    /// Reads and parses the next object from the PDF content stream.
    /// </summary>
    /// <returns>A <see cref="PdfObject"/> representing the parsed PDF object, or <see langword="null"/> if the object could
    /// not be read or is invalid.</returns>
    public PdfObject? ReadObject()
    {
        long startPos = Position;

        PdfValue? first = ReadNextValue();
        PdfValue? second = ReadNextValue();
        PdfValue? third = ReadNextValue();

        if (third is not PdfKeywordValue { Value: PdfKeyword.Obj })
        {
            Position = startPos;
            return null;
        }

        return FinishReadObject(first, second, startPos);
    }

    /// <summary>
    /// Probes the current position for an <c>N G obj</c> declaration, failing fast when the position
    /// cannot possibly be one. Used by speculative recovery scanning, which probes every byte offset in
    /// a file and would otherwise pay for a full value parse (including unbounded array/dictionary
    /// lookahead) at each failing offset.
    /// </summary>
    public PdfObject? ScanObject()
    {
        long startPos = Position;

        if (!HasLeadingDigit())
        {
            return null;
        }

        PdfValue? first = ReadNextValue();

        if (!HasLeadingDigit())
        {
            return null;
        }

        PdfValue? second = ReadNextValue();
        PdfValue? third = ReadNextValue();

        if (third is not PdfKeywordValue { Value: PdfKeyword.Obj })
        {
            Position = startPos;
            return null;
        }

        return FinishReadObject(first, second, startPos);
    }

    private PdfObject? FinishReadObject(PdfValue? first, PdfValue? second, long startPos)
    {
        int? objectNumber = first.AsInteger();
        int? generation = second.AsInteger();

        if (objectNumber == null || generation == null)
        {
            Position = startPos;
            return null;
        }

        PdfReference reference = new((uint)objectNumber.Value, generation.Value);
        _currentReference = reference;

        PdfValue? value = ReadNextValue();
        _currentReference = null;

        if (value == null)
        {
            Position = startPos;
            return null;
        }

        PdfObjectStreamReference? streamInfo = null;

        long preStreamPos = Position;
        PdfValue? possibleStreamOp = ReadNextValue();

        if (possibleStreamOp is PdfKeywordValue { Value: PdfKeyword.Stream })
        {
            PdfDictionary? dict = value.AsDictionary();
            if (dict == null)
            {
                Position = preStreamPos;
            }
            else
            {
                streamInfo = ReadRawStreamReference(dict, reference);
            }
        }
        else
        {
            Position = preStreamPos;
        }

        return new PdfObject(reference, _document, value, streamInfo);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private PdfObjectStreamReference? ReadRawStreamReference(PdfDictionary dict, in PdfReference reference)
    {
        if (dict == null)
        {
            return default;
        }

        SkipSingleEndOfLine();

        // A missing or non-numeric /Length leaves the length unknown; the endstream scan below recovers it.
        long declaredLength = dict.GetValue(PdfTokens.LengthKey).AsInteger() ?? 0;

        long streamStart = Position;

        if (declaredLength > 0 && declaredLength <= Length - Position)
        {
            Position += declaredLength;
            SkipSingleEndOfLine();

            if (TryConsumeToken(PdfByteScanner.EndStream))
            {
                return new PdfObjectStreamReference(streamStart, declaredLength, _decrypt);
            }

            Position = streamStart;
        }

        long distanceToEndStream = ScanForToken(PdfByteScanner.EndStream);
        if (distanceToEndStream <= 0)
        {
            return default;
        }

        // Look only at the last bytes of the stream: its start can be further back than the buffer reaches.
        int trailingLength = (distanceToEndStream >= 2) ? 2 : 1;
        Position = streamStart + distanceToEndStream - trailingLength;
        declaredLength = distanceToEndStream - RewindSingleEndOfLine(trailingLength);

        Position = streamStart + distanceToEndStream;
        Advance(PdfByteScanner.EndStream.Value.Length);

        return new PdfObjectStreamReference(streamStart, declaredLength, _decrypt);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool HasLeadingDigit()
    {
        SkipWhitespacesAndComments();

        return !IsAtEnd
            && PeekByte() >= Zero
            && PeekByte() <= Nine;
    }
}
