using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Cff;

/// <summary>
/// Orchestrates parsing of a CFF typeface: reads the header, the INDEX structures and the DICTs, charset,
/// encoding and FDSelect from the font's stream and delegates them to the relevant block parsers. The
/// CharStrings and Subr INDEXes are read by range only; their entries are read when a glyph is evaluated.
/// </summary>
public class CffTypefaceReader
{
    private const int HeaderLength = 4;
    private const int CharsetFormat0EntryLength = 2;
    private const int CharsetFormat1EntryLength = 3;
    private const int CharsetFormat2EntryLength = 4;
    private const int FdSelectFormat0EntryLength = 1;
    private const int FdSelectFormat3EntryLength = 3;
    private const int FdSelectFormat3FixedLength = 4;

    // A format byte, then at most 255 codes (format 0) or 255 two-byte ranges (format 1), then at most 255
    // three-byte supplements behind their count.
    private const int EncodingMaximumLength = 1 + 1 + (255 * 2) + 1 + (255 * 3);

    private readonly ILogger<CffTypefaceReader> _logger;
    private readonly CffTopDictReader _topDictReader;
    private readonly CffPrivateDictReader _privateDictReader;
    private readonly CffFdSelectReader _fdSelectReader;
    private readonly CffCharsetReader _charsetReader;
    private readonly CffEncodingReader _encodingReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="CffTypefaceReader"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    public CffTypefaceReader(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<CffTypefaceReader>();
        _topDictReader = new CffTopDictReader(loggerFactory.CreateLogger<CffTopDictReader>());
        _privateDictReader = new CffPrivateDictReader(loggerFactory.CreateLogger<CffPrivateDictReader>());
        _fdSelectReader = new CffFdSelectReader(loggerFactory.CreateLogger<CffFdSelectReader>());
        _charsetReader = new CffCharsetReader(loggerFactory.CreateLogger<CffCharsetReader>());
        _encodingReader = new CffEncodingReader(loggerFactory.CreateLogger<CffEncodingReader>());
    }

    /// <summary>
    /// Reads a CFF typeface from <paramref name="stream"/>, which the typeface keeps reading glyphs from.
    /// </summary>
    /// <param name="stream">The font's stream.</param>
    /// <param name="offset">Where the CFF program starts within <paramref name="stream"/>.</param>
    /// <param name="length">The length of the CFF program.</param>
    /// <returns>The parsed typeface, or null if the data is structurally malformed.</returns>
    public CffTypeface? Read(ReadOnlyFontStream stream, int offset, int length)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        CffSource source = new(stream, offset, length);
        byte[] header = source.Read(0, HeaderLength);

        if (header.Length < HeaderLength)
        {
            _logger.LogWarning("Failed to read CFF header: {Length} of {HeaderLength} bytes.", header.Length, HeaderLength);
            return null;
        }

        byte majorVersion = header[0];
        byte minorVersion = header[1];
        byte headerSize = header[2];

        CffIndex? nameIndex = source.ReadIndex(headerSize);
        if (nameIndex == null)
        {
            _logger.LogWarning("Failed to read CFF Name INDEX.");
            return null;
        }

        CffIndex? topDictIndex = source.ReadIndex(nameIndex.Value.EndPosition);
        if (topDictIndex == null)
        {
            _logger.LogWarning("Failed to read CFF Top DICT INDEX.");
            return null;
        }

        CffIndex? stringIndex = source.ReadIndex(topDictIndex.Value.EndPosition);
        if (stringIndex == null)
        {
            _logger.LogWarning("Failed to read CFF String INDEX.");
            return null;
        }

        CffIndex? globalSubrIndex = source.ReadIndex(stringIndex.Value.EndPosition);
        if (globalSubrIndex == null)
        {
            _logger.LogWarning("Failed to read CFF Global Subr INDEX.");
            return null;
        }

        ReadOnlyMemory<byte>[] names = source.ReadEntries(nameIndex.Value);
        ReadOnlyMemory<byte>[] topDicts = source.ReadEntries(topDictIndex.Value);
        ReadOnlyMemory<byte>[] strings = source.ReadEntries(stringIndex.Value);
        CffLazyIndex globalSubrs = new(source, globalSubrIndex.Value);

        if (names.Length != topDicts.Length)
        {
            _logger.LogWarning("CFF Name INDEX has {NameCount} entries but Top DICT INDEX has {TopDictCount}.", names.Length, topDicts.Length);
            return null;
        }

        var fonts = new CffFont[names.Length];
        for (int fontIndex = 0; fontIndex < fonts.Length; fontIndex++)
        {
            fonts[fontIndex] = ReadFont(names[fontIndex], topDicts[fontIndex], source, globalSubrs, strings);
        }

        return new CffTypeface
        {
            MajorVersion = majorVersion,
            MinorVersion = minorVersion,
            Fonts = fonts,
            Strings = strings,
            GlobalSubrs = globalSubrs
        };
    }

    private CffFont ReadFont(
        in ReadOnlyMemory<byte> nameEntry,
        in ReadOnlyMemory<byte> topDictEntry,
        in CffSource source,
        CffLazyIndex globalSubrs,
        ReadOnlyMemory<byte>[] strings)
    {
        CffTopDict topDict = _topDictReader.Read(topDictEntry.Span);
        CffPrivateDict? privateDict = ReadPrivateDict(topDict, source);
        CffFontDict dict = new() { TopDict = topDict, PrivateDict = privateDict };
        CffLazyIndex charStrings = ReadCharStrings(topDict, source);
        int glyphCount = charStrings.Count;
        CffFontDict[] fdArray = ReadFdArray(topDict, source);
        CffFdSelect? fdSelect = ReadFdSelect(topDict, glyphCount, source);

        int charsetOffset = topDict.CharsetOffset ?? CffConstants.CharsetPredefinedIsoAdobe;
        CffCharset? charset = _charsetReader.Read(charsetOffset, ReadCharsetData(charsetOffset, glyphCount, source), glyphCount);

        var characters = new CffCharacter[glyphCount];
        Dictionary<PdfFontString, ushort>? fontNameToGid = null;

        if (fdArray.Length > 0 && fdSelect != null)
        {
            // CID-keyed fonts carry CIDs rather than glyph-name SIDs in their charset, and the deprecated
            // seac-style endchar accent composition is not used with CIDFonts, so no name resolution is
            // needed here.
            var localSubrsByFdIndex = new CffLazyIndex[fdArray.Length];
            CffLazyIndex? fallbackLocalSubrs = null;

            for (int glyphIndex = 0; glyphIndex < glyphCount; glyphIndex++)
            {
                CffFontDict? glyphDict = null;
                CffLazyIndex glyphLocalSubrs;

                int fdIndex = (glyphIndex < fdSelect.FdIndexByGid.Length) ? fdSelect.FdIndexByGid[glyphIndex] : -1;
                if (fdIndex >= 0 && fdIndex < fdArray.Length)
                {
                    glyphDict = fdArray[fdIndex];
                    if (localSubrsByFdIndex[fdIndex] == null)
                    {
                        localSubrsByFdIndex[fdIndex] = ReadLocalSubrs(glyphDict.TopDict, glyphDict.PrivateDict, source);
                    }

                    glyphLocalSubrs = localSubrsByFdIndex[fdIndex];
                }
                else
                {
                    if (fdIndex >= 0)
                    {
                        _logger.LogWarning("CFF FDSelect references out-of-range Font DICT {FdIndex} (of {Count}) for GID {Gid}.", fdIndex, fdArray.Length, glyphIndex);
                    }

                    if (fallbackLocalSubrs == null)
                    {
                        fallbackLocalSubrs = ReadLocalSubrs(topDict, privateDict, source);
                    }

                    glyphLocalSubrs = fallbackLocalSubrs;
                }

                CffPrivateDict? glyphPrivateDict = glyphDict?.PrivateDict ?? privateDict;
                characters[glyphIndex] = new CffCharacter(glyphLocalSubrs, glyphPrivateDict, glyphDict);
            }
        }
        else
        {
            fontNameToGid = BuildNameToGid(charset, strings);
            CffLazyIndex localSubrs = ReadLocalSubrs(topDict, privateDict, source);

            for (int glyphIndex = 0; glyphIndex < glyphCount; glyphIndex++)
            {
                characters[glyphIndex] = new CffCharacter(localSubrs, privateDict, dict: null);
            }
        }

        CffEncoding? encoding = ReadEncoding(topDict, fdArray, charset, source);

        return new CffFont
        {
            Name = nameEntry,
            Dict = dict,
            FdArray = fdArray,
            FdSelect = fdSelect,
            Charset = charset,
            Encoding = encoding,
            CodeToName = BuildCodeToName(encoding, charset, strings),
            NameToGid = fontNameToGid,
            CharStrings = charStrings,
            GlobalSubrs = globalSubrs,
            Characters = characters
        };
    }

    private static PdfFontString[]? BuildCodeToName(CffEncoding? encoding, CffCharset? charset, ReadOnlyMemory<byte>[] strings)
    {
        if (encoding == null || charset == null)
        {
            return null;
        }

        var codeToName = new PdfFontString[256];
        for (int code = 0; code < codeToName.Length; code++)
        {
            ushort gid = encoding.GidByCode[code];
            if (gid >= charset.SidsByGid.Length)
            {
                continue;
            }

            codeToName[code] = CffCharset.ResolveGlyphName(charset.SidsByGid[gid], strings);
        }

        return codeToName;
    }

    /// <summary>
    /// Reads the bytes of an explicit charset at <paramref name="charsetOffset"/>, as many as its format can take
    /// for <paramref name="glyphCount"/> glyphs; none for a predefined charset.
    /// </summary>
    private static byte[] ReadCharsetData(int charsetOffset, int glyphCount, in CffSource source)
    {
        if (charsetOffset is CffConstants.CharsetPredefinedIsoAdobe or CffConstants.CharsetPredefinedExpert or CffConstants.CharsetPredefinedExpertSubset)
        {
            return Array.Empty<byte>();
        }

        byte[] format = source.Read(charsetOffset, 1);
        if (format.Length == 0)
        {
            return format;
        }

        int entryLength = format[0] switch
        {
            0 => CharsetFormat0EntryLength,
            1 => CharsetFormat1EntryLength,
            _ => CharsetFormat2EntryLength
        };

        return source.Read(charsetOffset, 1 + (entryLength * Math.Max(0, glyphCount - 1)));
    }

    private CffEncoding? ReadEncoding(CffTopDict topDict, CffFontDict[] fdArray, CffCharset? charset, in CffSource source)
    {
        // CID-keyed fonts select glyphs by CID via the charset, not by character code -- the CFF spec
        // requires Encoding to be absent (or predefined/unused) for them, so there is nothing to read.
        if (fdArray.Length > 0 || charset == null)
        {
            return null;
        }

        int encodingOffset = topDict.EncodingOffset ?? CffConstants.EncodingPredefinedStandard;
        byte[] encodingData = Array.Empty<byte>();

        if (encodingOffset != CffConstants.EncodingPredefinedStandard && encodingOffset != CffConstants.EncodingPredefinedExpert)
        {
            encodingData = source.Read(encodingOffset, EncodingMaximumLength);
        }

        return _encodingReader.Read(encodingOffset, encodingData, charset);
    }

    private static Dictionary<PdfFontString, ushort> BuildNameToGid(CffCharset? charset, ReadOnlyMemory<byte>[] strings)
    {
        Dictionary<PdfFontString, ushort> nameToGid = [];
        if (charset == null)
        {
            return nameToGid;
        }

        ushort[] sidsByGid = charset.SidsByGid;
        for (ushort glyphId = 0; glyphId < sidsByGid.Length; glyphId++)
        {
            PdfFontString glyphName = CffCharset.ResolveGlyphName(sidsByGid[glyphId], strings);
            if (!glyphName.IsEmpty && !nameToGid.ContainsKey(glyphName))
            {
                nameToGid[glyphName] = glyphId;
            }
        }

        return nameToGid;
    }

    private CffPrivateDict? ReadPrivateDict(CffTopDict topDict, in CffSource source)
    {
        if (topDict.PrivateDictOffset == null || topDict.PrivateDictSize == null)
        {
            return null;
        }

        int start = topDict.PrivateDictOffset.Value;
        int size = topDict.PrivateDictSize.Value;
        if (start < 0 || size < 0 || start + size > source.Length)
        {
            _logger.LogWarning("Invalid Private DICT range: offset={Offset}, size={Size}, length={Length}.", start, size, source.Length);
            return null;
        }

        return _privateDictReader.Read(source.Read(start, size));
    }

    private CffFontDict[] ReadFdArray(CffTopDict topDict, in CffSource source)
    {
        if (topDict.FdArrayOffset == null)
        {
            return Array.Empty<CffFontDict>();
        }

        CffIndex? fdIndex = source.ReadIndex(topDict.FdArrayOffset.Value);
        if (fdIndex == null)
        {
            _logger.LogWarning("Failed to read CFF FDArray INDEX at offset {Offset}.", topDict.FdArrayOffset.Value);
            return Array.Empty<CffFontDict>();
        }

        ReadOnlyMemory<byte>[] fdEntries = source.ReadEntries(fdIndex.Value);
        var fdArray = new CffFontDict[fdEntries.Length];
        for (int fdArrayIndex = 0; fdArrayIndex < fdEntries.Length; fdArrayIndex++)
        {
            CffTopDict fontDict = _topDictReader.Read(fdEntries[fdArrayIndex].Span);
            fdArray[fdArrayIndex] = new CffFontDict
            {
                TopDict = fontDict,
                PrivateDict = ReadPrivateDict(fontDict, source)
            };
        }

        return fdArray;
    }

    private CffFdSelect? ReadFdSelect(CffTopDict topDict, int glyphCount, in CffSource source)
    {
        if (topDict.FdSelectOffset == null)
        {
            return null;
        }

        int position = topDict.FdSelectOffset.Value;
        if (position < 0 || position >= source.Length)
        {
            _logger.LogWarning("Invalid CFF FDSelect offset {Offset}.", position);
            return null;
        }

        byte[] format = source.Read(position, 1);
        int length = (format[0] == 0)
            ? 1 + (FdSelectFormat0EntryLength * glyphCount)
            : 1 + FdSelectFormat3FixedLength + (FdSelectFormat3EntryLength * glyphCount);

        return _fdSelectReader.Read(source.Read(position, length), glyphCount);
    }

    private CffLazyIndex ReadCharStrings(CffTopDict topDict, in CffSource source)
    {
        if (topDict.CharStringsOffset == null)
        {
            return CffLazyIndex.Empty;
        }

        CffIndex? index = source.ReadIndex(topDict.CharStringsOffset.Value);
        if (index == null)
        {
            _logger.LogWarning("Failed to read CFF CharStrings INDEX at offset {Offset}.", topDict.CharStringsOffset.Value);
            return CffLazyIndex.Empty;
        }

        return new CffLazyIndex(source, index.Value);
    }

    private CffLazyIndex ReadLocalSubrs(CffTopDict topDict, CffPrivateDict? privateDict, in CffSource source)
    {
        if (privateDict?.SubrsOffset == null || topDict.PrivateDictOffset == null)
        {
            return CffLazyIndex.Empty;
        }

        int position = topDict.PrivateDictOffset.Value + privateDict.SubrsOffset.Value;
        CffIndex? index = source.ReadIndex(position);
        if (index == null)
        {
            _logger.LogWarning("Failed to read CFF Local Subr INDEX at offset {Offset}.", position);
            return CffLazyIndex.Empty;
        }

        return new CffLazyIndex(source, index.Value);
    }
}
