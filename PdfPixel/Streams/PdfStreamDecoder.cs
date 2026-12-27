using Microsoft.Extensions.Logging;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Tiff.Streams;
using System;
using System.IO;

namespace PdfPixel.Streams;

/// <summary>
/// Decodes PDF streams by applying their /Filter chain and /DecodeParms predictor.
/// Image formats (DCT, JPX, JBIG2, CCITT) are returned undecoded.
/// </summary>
public sealed class PdfStreamDecoder
{
    private readonly ILogger<PdfStreamDecoder> _logger;

    /// <summary>
    /// Initializes a new <see cref="PdfStreamDecoder"/> using the provided logger factory, decoding into blocks of
    /// <paramref name="memoryPool"/>.
    /// </summary>
    public PdfStreamDecoder(ILoggerFactory loggerFactory, PdfMemoryPool memoryPool)
    {
        _logger = loggerFactory.CreateLogger<PdfStreamDecoder>();
        MemoryPool = memoryPool ?? throw new ArgumentNullException(nameof(memoryPool));
    }

    /// <summary>
    /// Gets the memory pool streams are decoded into.
    /// </summary>
    public PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Decode the full stream (filters + predictor) into a block rented for <paramref name="category"/>, as long as
    /// the resulting bytes, first allocated at <paramref name="initialLength"/> bytes.
    /// </summary>
    public PdfMemoryBlock DecodeContentStream(
        Stream rawStream,
        int initialLength,
        PdfStreamFilter[] filters,
        int category,
        IPdfExecutionObserver? observer)
    {
        using PdfMemoryBlockWriter writer = new(MemoryPool, initialLength, category);

        DecodeContentStream(rawStream, filters, writer, observer);

        return writer.Detach();
    }

    /// <summary>
    /// Decode the full stream (filters + predictor), appending the resulting bytes to <paramref name="writer"/>.
    /// </summary>
    internal void DecodeContentStream(
        Stream rawStream,
        PdfStreamFilter[] filters,
        PdfMemoryBlockWriter writer,
        IPdfExecutionObserver? observer)
    {
        if (rawStream == null)
        {
            throw new ArgumentNullException(nameof(rawStream));
        }

        using Stream final = DecodeContentAsStream(rawStream, filters);

        writer.ReadFrom(final, observer);
    }

    /// <summary>
    /// Decode the stream and return a readable Stream (caller disposes).
    /// </summary>
    public Stream DecodeContentAsStream(
        Stream current,
        PdfStreamFilter[] filters)
    {
        if (filters == null)
        {
            throw new ArgumentNullException(nameof(filters));
        }

        for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
        {
            PdfStreamFilter streamFilter = filters[filterIndex];
            PdfFilterType filter = streamFilter.Filter;

            if (IsImageFilter(filter))
            {
                return current;
            }

            switch (filter)
            {
                case PdfFilterType.Unknown:
                {
                    break;
                }
                case PdfFilterType.FlateDecode:
                {
                    current = DecompressFlateData(current);
                    break;
                }
                case PdfFilterType.ASCIIHexDecode:
                {
                    current = new AsciiHexDecodeStream(current, leaveOpen: false);
                    break;
                }
                case PdfFilterType.ASCII85Decode:
                {
                    current = new Ascii85DecodeStream(current, leaveOpen: false);
                    break;
                }
                case PdfFilterType.LZWDecode:
                {
                    bool earlyChange = streamFilter.GetParameters<PdfLzwDecodeParameters>()?.EarlyChange ?? true;
                    current = new LzwDecodeStream(current, leaveOpen: false, earlyChange: earlyChange);
                    break;
                }
                case PdfFilterType.RunLengthDecode:
                {
                    current = new RunLengthDecodeStream(current, leaveOpen: false, endsAtNoOperation: true);
                    break;
                }
                case PdfFilterType.Crypt:
                {
                    break;
                }
                default:
                {
                    _logger.LogWarning("unknown filter '{FilterName}'; returning partially decoded stream.", filter);
                    return current;
                }
            }

            PdfFlateDecodeParameters? predictorParameters = streamFilter.GetParameters<PdfFlateDecodeParameters>();
            if (predictorParameters != null)
            {
                current = ApplyPredictorIfNeeded(current, predictorParameters);
            }
        }

        return current;
    }

    /// <summary>
    /// Returns whether <paramref name="filter"/> encodes an image, which the image decoders decode instead of this one.
    /// </summary>
    internal static bool IsImageFilter(PdfFilterType filter)
        => filter is PdfFilterType.DCTDecode or PdfFilterType.JPXDecode or PdfFilterType.JBIG2Decode or PdfFilterType.CCITTFaxDecode;

    /// <summary>
    /// Extracts the filter chain from a stream dictionary.
    /// </summary>
    internal static PdfFilterType[] GetFilters(PdfDictionary dictionary)
    {
        if (dictionary == null)
        {
            throw new ArgumentNullException(nameof(dictionary));
        }

        return GetFilters(dictionary.GetValue(PdfTokens.FilterKey));
    }

    /// <summary>
    /// Expands a <c>/Filter</c> value (a single name or an array of names) into the ordered filter chain.
    /// </summary>
    internal static PdfFilterType[] GetFilters(PdfValue? filterValue)
    {
        PdfArray? filterArray = filterValue.AsArray();

        if (filterArray != null)
        {
            var filters = new PdfFilterType[filterArray.Count];

            for (int index = 0; index < filters.Length; index++)
            {
                filters[index] = filterArray.GetNameOrDefault(index).AsEnum<PdfFilterType>();
            }

            return filters;
        }

        PdfString? filterName = filterValue.AsName();

        if (filterName != null)
        {
            return new PdfFilterType[] { filterName.Value.AsEnum<PdfFilterType>() };
        }

        return Array.Empty<PdfFilterType>();
    }

    /// <summary>
    /// Extracts the filter chain of a stream dictionary, pairing every filter with its /DecodeParms entry
    /// parsed as the parameters type of that filter.
    /// A single dictionary declared for a chain of several filters is parsed once for every filter.
    /// An array declared for a single filter name is ignored.
    /// </summary>
    internal static PdfStreamFilter[] GetStreamFilters(PdfDictionary dictionary)
    {
        if (dictionary == null)
        {
            throw new ArgumentNullException(nameof(dictionary));
        }

        return GetStreamFilters(dictionary.GetValue(PdfTokens.FilterKey), dictionary.GetValue(PdfTokens.DecodeParmsKey));
    }

    /// <summary>
    /// Extracts the filter chain a <c>/Filter</c> value declares, pairing every filter with its entry of the
    /// <c>/DecodeParms</c> value parsed as the parameters type of that filter, the way
    /// <see cref="GetStreamFilters(PdfDictionary)"/> reads them from a stream dictionary.
    /// </summary>
    internal static PdfStreamFilter[] GetStreamFilters(PdfValue? filterValue, PdfValue? decodeParmsValue)
    {
        PdfFilterType[] filters = GetFilters(filterValue);
        var streamFilters = new PdfStreamFilter[filters.Length];

        PdfDictionary? sharedParms = decodeParmsValue.AsDictionary();
        PdfArray? parmsArray = null;
        if (filterValue is PdfArrayValue)
        {
            parmsArray = decodeParmsValue.AsArray();
        }

        if (sharedParms == null && parmsArray != null && parmsArray.Count == 1 && filters.Length > 1)
        {
            sharedParms = parmsArray.GetDictionary(0);
        }

        for (int filterIndex = 0; filterIndex < filters.Length; filterIndex++)
        {
            PdfDictionary? filterParms = sharedParms;
            if (filterParms == null && parmsArray != null && filterIndex < parmsArray.Count)
            {
                filterParms = parmsArray.GetDictionary(filterIndex);
            }

            PdfFilterType filter = filters[filterIndex];
            streamFilters[filterIndex] = new PdfStreamFilter(filter, PdfDecodeParameters.FromDictionary(filter, filterParms));
        }

        return streamFilters;
    }

    private Stream ApplyPredictorIfNeeded(Stream decoded, PdfFlateDecodeParameters decodeParameters)
    {
        int predictor = decodeParameters.Predictor ?? 1;
        if (predictor <= 1)
        {
            return decoded;
        }

        if (predictor != 2 && (predictor < 10 || predictor > 15))
        {
            _logger.LogWarning("Unsupported predictor {Predictor}; skipping predictor stage.", predictor);
            return decoded;
        }

        int colors = decodeParameters.Colors ?? 1;
        int bitsPerComponent = decodeParameters.BitsPerComponent ?? 8;
        int columns = decodeParameters.Columns ?? 1;

        if (columns <= 0)
        {
            _logger.LogWarning("Predictor specified without valid /Columns; skipping predictor stage.");
            return decoded;
        }

        return new PredictorDecodeStream(decoded, predictor, colors, bitsPerComponent, columns, leaveOpen: false);
    }

    private static Stream DecompressFlateData(Stream compressed)
    {
        if (compressed == null)
        {
            return Stream.Null;
        }

        if (compressed.CanSeek)
        {
            if (compressed.Length - compressed.Position < 2)
            {
                compressed.Dispose();
                return Stream.Null;
            }

            compressed.ReadByte();
            compressed.ReadByte();
        }
        else
        {
            var headerBytes = new byte[2];
            int readCount = compressed.Read(headerBytes, 0, 2);
            if (readCount < 2)
            {
                compressed.Dispose();
                return Stream.Null;
            }
        }

        return new FlateDecodeStream(compressed);
    }
}
