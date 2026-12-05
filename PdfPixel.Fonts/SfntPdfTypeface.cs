using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPixel.Fonts.Cff;
using PdfPixel.Fonts.Encodings;
using PdfPixel.Fonts.Geometry;
using PdfPixel.Fonts.Sfnt;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PdfPixel.Fonts;

/// <summary>
/// An <see cref="IPdfTypeface"/> backed by an SFNT font program, with either TrueType ("glyf") or
/// CFF-flavored (OpenType "CFF ") outlines.
/// </summary>
public sealed class SfntPdfTypeface : IPdfTypeface
{
    private const int ReplacementCharacter = 0xFFFD;

    private static readonly (ushort PlatformId, ushort EncodingId)[] PreferredUnicodeCmapSubtables =
    [
        (3, 1), // Windows, Unicode BMP
        (3, 10), // Windows, Unicode full repertoire
        (0, 4), // Unicode full repertoire
        (0, 3), // Unicode BMP
        (0, 6), // Unicode full repertoire (variation)
        (0, 2), // Unicode, ISO/IEC 10646 semantics
        (0, 1), // Unicode, Unicode 1.1 semantics
        (0, 0) // Unicode, Unicode 1.0 semantics
    ];

    private static readonly Encoding MacintoshEncoding = Encoding.GetEncoding("ISO-8859-1");

    private static readonly (ushort PlatformId, Encoding Encoding)[] PreferredNamePlatforms =
    [
        (3, Encoding.BigEndianUnicode), // Windows, big-endian UTF-16 in every encoding it defines
        (0, Encoding.BigEndianUnicode), // Unicode, big-endian UTF-16
        (1, MacintoshEncoding) // Macintosh, single byte per character
    ];

    private static readonly CffCharStringEvaluator PathEvaluator = new(NullLogger<CffCharStringEvaluator>.Instance);

    private readonly SfntFont _font;
    private readonly SfntHead _head;
    private readonly SfntMaxp _maxp;
    private readonly CffFont? _cffFont;
    private readonly ReadOnlyFontStream _fontStream;
    private readonly SfntFontProcessor _processor;
    private readonly SfntPdfTypefaceParameters _parameters;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntPdfTypeface"/> class by reading an SFNT
    /// font program from a stream, then parsing it, using <see cref="SfntPdfTypefaceParameters.Default"/>.
    /// Takes ownership of <paramref name="fontStream"/>; it is disposed together with this instance.
    /// </summary>
    /// <param name="fontStream">Stream containing the raw SFNT font program bytes.</param>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    public SfntPdfTypeface(Stream fontStream, ILoggerFactory loggerFactory)
        : this(fontStream, loggerFactory, SfntPdfTypefaceParameters.Default)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntPdfTypeface"/> class by reading an SFNT
    /// font program from a stream, then parsing it. Takes ownership of <paramref name="fontStream"/>;
    /// it is disposed together with this instance.
    /// </summary>
    /// <param name="fontStream">Stream containing the raw SFNT font program bytes.</param>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    /// <param name="parameters">Construction parameters.</param>
    public SfntPdfTypeface(Stream fontStream, ILoggerFactory loggerFactory, SfntPdfTypefaceParameters parameters)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        _fontStream = ReadOnlyFontStream.Create(fontStream, leaveOpen: false);
        _processor = new SfntFontProcessor(loggerFactory);
        _parameters = parameters;

        SfntFont? font = _processor.Read(_fontStream, parameters.TtcIndex);
        if (font == null || font.Head == null || font.Maxp == null)
        {
            throw new ArgumentException("Data is not a valid SFNT font program.", nameof(fontStream));
        }

        _font = font;
        _head = font.Head;
        _maxp = font.Maxp;

        if (font.CffTypeface?.Fonts.Length > 0)
        {
            _cffFont = font.CffTypeface.Fonts[0];
        }

        Metrics = BuildMetrics(font, _head);
        IsSymbolEncoded = DetectSymbolEncoding(font);
    }

    /// <summary>
    /// Gets the parsed SFNT font data this instance wraps.
    /// </summary>
    public SfntFont SfntFont => _font;

    /// <summary>
    /// <see langword="true"/> when this typeface addresses its glyphs only through a Windows Symbol
    /// (3, 0) "cmap" subtable, with no Unicode subtable at all. Its glyphs are selected by character
    /// code through <see cref="GetGidByCode"/>; a Unicode value carries no meaning for it.
    /// </summary>
    public bool IsSymbolEncoded { get; }

    /// <inheritdoc/>
    public PdfFontMetrics Metrics { get; }

    /// <summary>
    /// Gets the parameters this instance was constructed with.
    /// </summary>
    public SfntPdfTypefaceParameters Parameters => _parameters;

    /// <inheritdoc/>
    public Stream GetFontStream()
    {
        if (_parameters.RepackTypeface)
        {
            byte[] repackedFontBytes = _processor.Write(_font, _fontStream, _parameters.Repack);
            return new MemoryStream(repackedFontBytes, writable: false);
        }

        return ReadOnlyFontStream.Create(_fontStream, leaveOpen: true);
    }

    /// <inheritdoc/>
    public bool IsGidExists(ushort gid) => (_cffFont != null) ? gid < _cffFont.Characters.Length : gid < _maxp.NumGlyphs;

    /// <inheritdoc/>
    public float? GetWidth(ushort gid)
    {
        SfntHmtx? hmtx = _processor.GetHmtx(_font, _fontStream);

        return (hmtx != null && gid < hmtx.Metrics.Count) ? hmtx.Metrics[gid].AdvanceWidth / (float)_head.UnitsPerEm : null;
    }

    /// <inheritdoc/>
    public ReadOnlyMemory<byte> GetPath(ushort gid)
    {
        if (_cffFont != null)
        {
            if (gid >= _cffFont.Characters.Length)
            {
                return ReadOnlyMemory<byte>.Empty;
            }

            return PathEvaluator.ResolvePath(_cffFont, _cffFont.Characters[gid]);
        }

        float unitsPerEmScale = 1f / _head.UnitsPerEm;
        PdfFontMatrix matrix = new(unitsPerEmScale, 0, 0, 0, unitsPerEmScale, 0);

        return _processor.ResolvePath(_font, gid, _fontStream, matrix);
    }

    /// <inheritdoc/>
    public float? GetStandardVerticalStemWidth(ushort gid)
    {
        if (_cffFont == null || gid >= _cffFont.Characters.Length)
        {
            return null;
        }

        return _cffFont.Characters[gid].GetStandardVerticalStemWidth(_cffFont);
    }

    /// <inheritdoc/>
    public float? GetStandardHorizontalStemWidth(ushort gid)
    {
        if (_cffFont == null || gid >= _cffFont.Characters.Length)
        {
            return null;
        }

        return _cffFont.Characters[gid].GetStandardHorizontalStemWidth(_cffFont);
    }

    /// <summary>
    /// Gets the mapping from glyph name to glyph ID the "post" table states, read on first use, or
    /// <see langword="null"/> when the font carries no glyph names.
    /// </summary>
    public IReadOnlyDictionary<PdfFontString, ushort>? GetNameToGid() => _processor.GetNameToGid(_font, _fontStream);

    /// <inheritdoc/>
    public ushort? GetGid(string unicode)
    {
        if (string.IsNullOrEmpty(unicode) || _font.Cmap == null)
        {
            return null;
        }

        int codepoint;
        if (unicode.Length > 1 && char.IsSurrogatePair(unicode[0], unicode[1]))
        {
            codepoint = char.ConvertToUtf32(unicode[0], unicode[1]);
        }
        else if (char.IsSurrogate(unicode[0]))
        {
            codepoint = ReplacementCharacter;
        }
        else
        {
            codepoint = unicode[0];
        }

        foreach ((ushort platformId, ushort encodingId) in PreferredUnicodeCmapSubtables)
        {
            foreach (SfntCmapSubtable subtable in _font.Cmap.Subtables)
            {
                if (subtable.PlatformId != platformId || subtable.EncodingId != encodingId)
                {
                    continue;
                }

                ushort? gid = GetGid(subtable, codepoint);
                if (gid != null)
                {
                    return gid;
                }
            }
        }

        // A symbol font (e.g. Wingdings) has no genuine Unicode cmap subtable; its only subtable is
        // Windows Symbol (3, 0). Tried last, after every genuine Unicode subtable has failed.
        return GetGidByCode(codepoint);
    }

    /// <summary>
    /// Gets the glyph id this typeface's Windows Symbol (3, 0) "cmap" subtable maps the given character
    /// code to, or <see langword="null"/> when it has no such subtable or the subtable does not map the
    /// code. Both the 0xF000-0xF0FF wrapped form the PDF specification's symbolic TrueType convention
    /// (9.6.6.4) prescribes and the bare code are tried, the wrapped form first.
    /// </summary>
    /// <param name="code">The character code to look up.</param>
    public ushort? GetGidByCode(int code)
    {
        if (_font.Cmap == null)
        {
            return null;
        }

        foreach (SfntCmapSubtable subtable in _font.Cmap.Subtables)
        {
            if (subtable.Encoding != PdfFontEncoding.SymbolEncoding)
            {
                continue;
            }

            ushort? gid = GetGid(subtable, 0xF000 | code) ?? GetGid(subtable, code);
            if (gid != null)
            {
                return gid;
            }
        }

        return null;
    }

    /// <summary>
    /// Reports whether <paramref name="font"/>'s "cmap" offers a Windows Symbol (3, 0) subtable and no
    /// Unicode subtable at all.
    /// </summary>
    private static bool DetectSymbolEncoding(SfntFont font)
    {
        if (font.Cmap == null)
        {
            return false;
        }

        var hasSymbolSubtable = false;

        foreach (SfntCmapSubtable subtable in font.Cmap.Subtables)
        {
            foreach ((ushort platformId, ushort encodingId) in PreferredUnicodeCmapSubtables)
            {
                if (subtable.PlatformId == platformId && subtable.EncodingId == encodingId)
                {
                    return false;
                }
            }

            if (subtable.Encoding == PdfFontEncoding.SymbolEncoding)
            {
                hasSymbolSubtable = true;
            }
        }

        return hasSymbolSubtable;
    }

    /// <summary>
    /// Resolves a glyph id for <paramref name="code"/> from <paramref name="subtable"/>, resolving the
    /// subtable's ranges on first use.
    /// </summary>
    /// <param name="subtable">The cmap subtable to query. Must belong to <see cref="SfntFont"/>.</param>
    /// <param name="code">The subtable-native code to look up.</param>
    public ushort? GetGid(SfntCmapSubtable subtable, int code) => _processor.GetCmapGid(_font, subtable, code, _fontStream);

    private static PdfFontMetrics BuildMetrics(SfntFont font, SfntHead head)
    {
        SfntOs2? os2 = font.Os2;
        SfntHhea? hhea = font.Hhea;
        SfntPost? post = font.Post;

        float unitsPerEm = head.UnitsPerEm;
        (float ascent, float descent) = ResolveVerticalExtents(os2, hhea, head);
        float italicAngle = post?.ItalicAngle ?? 0f;
        ushort fsSelection = os2?.FsSelection ?? 0;

        return new PdfFontMetrics
        {
            FontName = ResolveFontName(font.Name),
            FamilyName = ResolveFamilyName(font.Name),
            UnitsPerEm = unitsPerEm,
            Ascent = ascent / unitsPerEm,
            Descent = descent / unitsPerEm,
            CapHeight = (os2?.SCapHeight ?? 0f) / unitsPerEm,
            XHeight = (os2?.SxHeight ?? 0f) / unitsPerEm,
            ItalicAngle = italicAngle,
            BoundingBoxLeft = head.XMin / unitsPerEm,
            BoundingBoxBottom = head.YMin / unitsPerEm,
            BoundingBoxRight = head.XMax / unitsPerEm,
            BoundingBoxTop = head.YMax / unitsPerEm,
            AvgWidth = (os2?.XAvgCharWidth ?? 0f) / unitsPerEm,
            Weight = os2?.UsWeightClass ?? 400,
            Width = os2?.UsWidthClass ?? 5,
            IsForceBold = (fsSelection & 0x0020) != 0, // OS/2 fsSelection bit 5: BOLD
            IsItalic = italicAngle != 0f || (fsSelection & 0x0001) != 0, // OS/2 fsSelection bit 0: ITALIC
            Panose = os2?.Panose
        };
    }

    private static (float Ascent, float Descent) ResolveVerticalExtents(SfntOs2? os2, SfntHhea? hhea, SfntHead head)
    {
        float ascent = 0f;
        float descent = 0f;

        if (os2 != null)
        {
            ascent = os2.STypoAscender;
            descent = os2.STypoDescender;
        }

        if (ascent == 0f && descent == 0f && hhea != null)
        {
            ascent = hhea.Ascender;
            descent = hhea.Descender;
        }

        if (ascent == 0f && descent == 0f)
        {
            ascent = head.YMax;
            descent = head.YMin;
        }

        // "OS/2" sTypoDescender and "hhea" descender are negative below the baseline; a positive one
        // over a "head" yMin that is negative is a sign error.
        if (descent > 0f && head.YMin < 0f)
        {
            descent = -descent;
        }

        return (ascent, descent);
    }

    private static PdfFontString ResolveFontName(SfntName? name)
    {
        if (name == null)
        {
            return PdfFontString.Empty;
        }

        return FindNameRecord(name, nameId: 6)
            ?? FindNameRecord(name, nameId: 4)
            ?? FindNameRecord(name, nameId: 1)
            ?? PdfFontString.Empty;
    }

    private static PdfFontString ResolveFamilyName(SfntName? name)
    {
        if (name == null)
        {
            return PdfFontString.Empty;
        }

        return FindNameRecord(name, nameId: 16)
            ?? FindNameRecord(name, nameId: 1)
            ?? PdfFontString.Empty;
    }

    /// <summary>
    /// Finds the name record carrying <paramref name="nameId"/>, taking the platforms in
    /// <see cref="PreferredNamePlatforms"/> order and decoding the record in the text encoding its
    /// platform stores names in.
    /// </summary>
    private static PdfFontString? FindNameRecord(SfntName name, ushort nameId)
    {
        foreach ((ushort platformId, Encoding encoding) in PreferredNamePlatforms)
        {
            foreach (SfntNameRecord record in name.Records)
            {
                if (record.NameId != nameId || record.PlatformId != platformId)
                {
                    continue;
                }

                return (PdfFontString)encoding.GetString(record.Value.ToArray());
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public void Dispose() => _fontStream.Dispose();
}
