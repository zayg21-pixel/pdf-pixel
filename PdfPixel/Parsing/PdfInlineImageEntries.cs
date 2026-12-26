using PdfPixel.Objects;
using PdfPixel.Rendering.Operators;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Parsing;

/// <summary>
/// The entries of an inline image, the keys and values between its BI and ID operators, read under their full or
/// abbreviated keys, the first of a repeated key winning. Numbers and booleans are held by value; the other entries are
/// held as their extent in the content stream and parsed when asked for.
/// </summary>
internal readonly struct PdfInlineImageEntries
{
    private readonly PdfContentStreamValue? _colorSpace;
    private readonly PdfContentStreamValue? _decode;
    private readonly PdfContentStreamValue? _filter;
    private readonly PdfContentStreamValue? _decodeParms;
    private readonly PdfContentStreamValue? _intent;

    /// <summary>
    /// Reads the entries of the inline image whose <paramref name="entries"/> extent the content stream
    /// <paramref name="context"/> reads holds.
    /// </summary>
    public PdfInlineImageEntries(in PdfParseContext context, in PdfContentStreamValue entries)
    {
        IPdfDocumentInternal document = context.Document ?? throw new InvalidOperationException("Inline images are read only from a content stream context.");
        PdfParseContext entriesContext = new(context.Slice(entries.Value, entries.Length), document);
        PdfParser parser = new(entriesContext, document, PdfParserMode.ContentStream);

        int? width = null;
        int? height = null;
        int? bitsPerComponent = null;
        bool? imageMask = null;
        bool? interpolate = null;
        PdfContentStreamValue? colorSpace = null;
        PdfContentStreamValue? decode = null;
        PdfContentStreamValue? filter = null;
        PdfContentStreamValue? decodeParms = null;
        PdfContentStreamValue? intent = null;

        while (parser.TryReadContentStreamValue(out PdfContentStreamValue keyToken))
        {
            PdfString? key = keyToken.GetPdfValue(entriesContext).AsName();

            if (key == null || !parser.TryReadContentStreamValue(out PdfContentStreamValue valueToken))
            {
                break;
            }

            // Extents are kept relative to the content stream, so values parse from it later.
            PdfContentStreamValue value = valueToken;

            if (valueToken.Kind == PdfContentStreamValueKind.Value)
            {
                value = new PdfContentStreamValue(PdfContentStreamValueKind.Value, entries.Value + valueToken.Value, valueToken.Length);
            }

            switch (key.Value.AsEnum<PdfInlineImageProperty>())
            {
                case PdfInlineImageProperty.Width:
                {
                    width ??= value.AsInteger();
                    break;
                }
                case PdfInlineImageProperty.Height:
                {
                    height ??= value.AsInteger();
                    break;
                }
                case PdfInlineImageProperty.BitsPerComponent:
                {
                    bitsPerComponent ??= value.AsInteger();
                    break;
                }
                case PdfInlineImageProperty.ColorSpace:
                {
                    colorSpace ??= value;
                    break;
                }
                case PdfInlineImageProperty.Decode:
                {
                    decode ??= value;
                    break;
                }
                case PdfInlineImageProperty.DecodeParms:
                {
                    decodeParms ??= value;
                    break;
                }
                case PdfInlineImageProperty.Filter:
                {
                    filter ??= value;
                    break;
                }
                case PdfInlineImageProperty.ImageMask:
                {
                    imageMask ??= GetBoolean(value);
                    break;
                }
                case PdfInlineImageProperty.Interpolate:
                {
                    interpolate ??= GetBoolean(value);
                    break;
                }
                case PdfInlineImageProperty.Intent:
                {
                    intent ??= value;
                    break;
                }
            }
        }

        Width = width;
        Height = height;
        BitsPerComponent = bitsPerComponent;
        ImageMask = imageMask;
        Interpolate = interpolate;
        _colorSpace = colorSpace;
        _decode = decode;
        _filter = filter;
        _decodeParms = decodeParms;
        _intent = intent;
    }

    /// <summary>
    /// Gets the /Width entry; null when absent.
    /// </summary>
    public int? Width { get; }

    /// <summary>
    /// Gets the /Height entry; null when absent.
    /// </summary>
    public int? Height { get; }

    /// <summary>
    /// Gets the /BitsPerComponent entry; null when absent.
    /// </summary>
    public int? BitsPerComponent { get; }

    /// <summary>
    /// Gets the /ImageMask entry; null when absent.
    /// </summary>
    public bool? ImageMask { get; }

    /// <summary>
    /// Gets the /Interpolate entry; null when absent.
    /// </summary>
    public bool? Interpolate { get; }

    /// <summary>
    /// Returns the /ColorSpace entry, parsed from the content stream <paramref name="context"/> reads; null when absent.
    /// </summary>
    public PdfValue? GetColorSpace(in PdfParseContext context) => GetValue(_colorSpace, context);

    /// <summary>
    /// Returns the /Decode entry, parsed from the content stream <paramref name="context"/> reads; null when absent.
    /// </summary>
    public PdfValue? GetDecode(in PdfParseContext context) => GetValue(_decode, context);

    /// <summary>
    /// Returns the /Filter entry, parsed from the content stream <paramref name="context"/> reads; null when absent.
    /// </summary>
    public PdfValue? GetFilter(in PdfParseContext context) => GetValue(_filter, context);

    /// <summary>
    /// Returns the /DecodeParms entry, parsed from the content stream <paramref name="context"/> reads; null when absent.
    /// </summary>
    public PdfValue? GetDecodeParms(in PdfParseContext context) => GetValue(_decodeParms, context);

    /// <summary>
    /// Returns the /Intent entry, parsed from the content stream <paramref name="context"/> reads; null when absent.
    /// </summary>
    public PdfValue? GetIntent(in PdfParseContext context) => GetValue(_intent, context);

    /// <summary>
    /// Returns the first filter of the /Filter entry, parsed from the content stream <paramref name="context"/> reads, whose
    /// end-of-data marker ends the data; null when the data is not filtered.
    /// </summary>
    public PdfFilterType? GetFirstFilter(in PdfParseContext context)
    {
        List<PdfFilterType> filters = PdfStreamDecoder.GetFilters(GetFilter(context));

        if (filters.Count > 0)
        {
            return filters[0];
        }
        else
        {
            return null;
        }
    }

    /// <summary>
    /// Returns the length of the data when it is not filtered, from the size, bits per component and color space, parsed from
    /// the content stream <paramref name="context"/> reads (<see cref="PdfInlineImageDataScanner.GetRawDataLength"/>).
    /// </summary>
    public int? GetRawDataLength(in PdfParseContext context)
        => PdfInlineImageDataScanner.GetRawDataLength(Width, Height, BitsPerComponent, ImageMask ?? false, GetColorSpace(context));

    private static bool? GetBoolean(in PdfContentStreamValue value)
    {
        if (value.Kind == PdfContentStreamValueKind.Boolean)
        {
            return value.Value != 0;
        }
        else
        {
            return null;
        }
    }

    private static PdfValue? GetValue(PdfContentStreamValue? value, in PdfParseContext context)
    {
        if (value == null)
        {
            return null;
        }
        else
        {
            return value.Value.GetPdfValue(context);
        }
    }
}
