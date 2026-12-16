using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads a full SFNT font through its per-table models: decodes the container via
/// <see cref="SfntContainerProcessor"/>, then parses every table that has a dedicated processor
/// (head, hhea, maxp, OS/2, name, cmap, post, gasp, CFF); "hmtx", "loca" and the "post" glyph names, like the
/// "cmap" subtables, are parsed on first use. Tables without a processor remain accessible only as a byte range on
/// <see cref="SfntFont.Tables"/>.
/// </summary>
public class SfntFontProcessor
{
    private readonly ILogger<SfntFontProcessor> _logger;
    private readonly SfntContainerProcessor _containerProcessor;
    private readonly SfntHeadProcessor _headProcessor;
    private readonly SfntHheaProcessor _hheaProcessor;
    private readonly SfntMaxpProcessor _maxpProcessor;
    private readonly SfntHmtxProcessor _hmtxProcessor;
    private readonly SfntOs2Processor _os2Processor;
    private readonly SfntNameProcessor _nameProcessor;
    private readonly SfntCmapProcessor _cmapProcessor;
    private readonly SfntPostProcessor _postProcessor;
    private readonly SfntGaspProcessor _gaspProcessor;
    private readonly SfntLocaProcessor _locaProcessor;
    private readonly SfntGlyfProcessor _glyfProcessor;
    private readonly SfntCffProcessor _cffProcessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntFontProcessor"/> class.
    /// </summary>
    /// <param name="loggerFactory">Logger factory used for structured diagnostics during parsing.</param>
    public SfntFontProcessor(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<SfntFontProcessor>();
        _containerProcessor = new SfntContainerProcessor(loggerFactory.CreateLogger<SfntContainerProcessor>());
        _headProcessor = new SfntHeadProcessor(loggerFactory.CreateLogger<SfntHeadProcessor>());
        _hheaProcessor = new SfntHheaProcessor(loggerFactory.CreateLogger<SfntHheaProcessor>());
        _maxpProcessor = new SfntMaxpProcessor(loggerFactory.CreateLogger<SfntMaxpProcessor>());
        _hmtxProcessor = new SfntHmtxProcessor(loggerFactory.CreateLogger<SfntHmtxProcessor>());
        _os2Processor = new SfntOs2Processor(loggerFactory.CreateLogger<SfntOs2Processor>());
        _nameProcessor = new SfntNameProcessor(loggerFactory.CreateLogger<SfntNameProcessor>());
        _cmapProcessor = new SfntCmapProcessor(loggerFactory.CreateLogger<SfntCmapProcessor>());
        _postProcessor = new SfntPostProcessor(loggerFactory.CreateLogger<SfntPostProcessor>());
        _gaspProcessor = new SfntGaspProcessor(loggerFactory.CreateLogger<SfntGaspProcessor>());
        _locaProcessor = new SfntLocaProcessor(loggerFactory.CreateLogger<SfntLocaProcessor>());
        _glyfProcessor = new SfntGlyfProcessor(loggerFactory);
        _cffProcessor = new SfntCffProcessor(loggerFactory);
    }

    /// <summary>
    /// Reads a full SFNT font from <paramref name="stream"/>. Returns null if the container itself is
    /// unparsable; a table with a dedicated processor that fails to parse is left null on the
    /// result rather than failing the whole read.
    /// </summary>
    public SfntFont? Read(ReadOnlyFontStream stream) => Read(stream, ttcIndex: 0);

    /// <summary>
    /// Reads a full SFNT font from <paramref name="stream"/>, at the given font index within a
    /// TrueType Collection ("ttcf") file. Returns null if the container itself is unparsable; a table
    /// with a dedicated processor that fails to parse is left null on the result rather than failing
    /// the whole read.
    /// </summary>
    public SfntFont? Read(ReadOnlyFontStream stream, int ttcIndex)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        SfntContainer? container = _containerProcessor.Read(stream, ttcIndex);
        if (container == null)
        {
            _logger.LogWarning("Failed to read sfnt font: container is unparsable.");
            return null;
        }

        SfntFont font = new()
        {
            Version = container.Version,
            Tables = new List<SfntTableRecord>(container.Tables)
        };

        SfntTableRecord? headRecord = container.FindTable(SfntTableTags.Head);
        if (headRecord != null)
        {
            font.Head = _headProcessor.Read(stream.GetMemory(headRecord.Value));
        }

        SfntTableRecord? cffRecord = container.FindTable(SfntTableTags.Cff);
        SfntTableRecord? locaRecord = container.FindTable(SfntTableTags.Loca);
        SfntTableRecord? glyfRecord = container.FindTable(SfntTableTags.Glyf);

        // Every remaining table is sized by the glyph count, so "maxp" is synthesized rather than
        // left absent - a font without one is otherwise unusable even when its outlines are intact.
        SfntMaxp maxp;
        SfntTableRecord? maxpRecord = container.FindTable(SfntTableTags.Maxp);
        if (maxpRecord != null)
        {
            maxp = _maxpProcessor.Read(stream.GetMemory(maxpRecord.Value));
        }
        else
        {
            _logger.LogWarning("Font has no 'maxp' table; synthesizing one from the glyph count 'loca' implies.");
            maxp = SfntMaxpProcessor.CreateDefault(numGlyphs: 0, hasTrueTypeOutlines: cffRecord == null);
        }

        if (maxp.NumGlyphs == 0)
        {
            maxp.NumGlyphs = DeriveNumGlyphs(locaRecord, font.Head);
        }

        font.Maxp = maxp;

        SfntTableRecord? hmtxRecord = container.FindTable(SfntTableTags.Hmtx);

        // Writing drops "hmtx" when there is no "hhea" to state how many long entries it holds, so a
        // font whose metrics are intact would still lose them all to a missing header.
        SfntHhea hhea;
        SfntTableRecord? hheaRecord = container.FindTable(SfntTableTags.Hhea);
        if (hheaRecord != null)
        {
            hhea = _hheaProcessor.Read(stream.GetMemory(hheaRecord.Value));
        }
        else
        {
            _logger.LogWarning("Font has no 'hhea' table; synthesizing one from the vertical bounds 'head' states.");
            hhea = SfntHheaProcessor.CreateDefault(
                ascender: font.Head?.YMax ?? 0,
                descender: font.Head?.YMin ?? 0,
                numberOfHMetrics: 0);
        }

        ushort longEntryLimit = DeriveLongEntryLimit(hmtxRecord, maxp.NumGlyphs);
        if (hmtxRecord != null && (hhea.NumberOfHMetrics == 0 || hhea.NumberOfHMetrics > longEntryLimit))
        {
            // Recovers a header that states no long entries at all, and caps one that states more
            // than "hmtx" has the bytes to hold, so the count always describes entries that exist.
            hhea.NumberOfHMetrics = longEntryLimit;
        }

        if (hhea.NumberOfHMetrics > maxp.NumGlyphs)
        {
            // "hmtx" holds one long entry per glyph at most, so a numberOfHMetrics past numGlyphs
            // describes entries that cannot exist. Clamping it here - rather than only where "hmtx" is
            // read - keeps the two tables telling the same story.
            hhea.NumberOfHMetrics = maxp.NumGlyphs;
        }

        font.Hhea = hhea;

        font.HmtxRecord = hmtxRecord;

        SfntTableRecord? os2Record = container.FindTable(SfntTableTags.Os2);
        if (os2Record != null)
        {
            font.Os2 = _os2Processor.Read(stream.GetMemory(os2Record.Value));
        }

        SfntTableRecord? nameRecord = container.FindTable(SfntTableTags.Name);
        if (nameRecord != null)
        {
            font.Name = _nameProcessor.Read(stream.GetMemory(nameRecord.Value));
        }

        SfntTableRecord? cmapRecord = container.FindTable(SfntTableTags.Cmap);
        if (cmapRecord != null)
        {
            font.Cmap = _cmapProcessor.Read(new SfntCmapSource(stream, cmapRecord.Value));
            font.CmapRecord = cmapRecord;
        }

        SfntTableRecord? postRecord = container.FindTable(SfntTableTags.Post);
        if (postRecord != null)
        {
            font.Post = _postProcessor.Read(stream.GetMemory(postRecord.Value));
            font.PostRecord = postRecord;
        }

        SfntTableRecord? gaspRecord = container.FindTable(SfntTableTags.Gasp);
        if (gaspRecord != null)
        {
            font.Gasp = _gaspProcessor.Read(stream.GetMemory(gaspRecord.Value));
        }

        if (cffRecord != null)
        {
            font.CffTypeface = _cffProcessor.Read(stream, cffRecord.Value);
        }

        if (locaRecord != null && glyfRecord != null && font.Head != null && font.Maxp != null)
        {
            font.Glyf = new SfntGlyf();
            font.GlyfRecord = glyfRecord;
            font.LocaRecord = locaRecord;
        }

        return font;
    }

    /// <summary>
    /// Recovers the glyph count from "loca"'s own length, which holds one entry per glyph plus a
    /// trailing sentinel, at the entry width "head" states. Returns 0 when the font has neither -
    /// leaving the count unknown rather than guessing one the outlines cannot back.
    /// </summary>
    private static ushort DeriveNumGlyphs(SfntTableRecord? locaRecord, SfntHead? head)
    {
        if (locaRecord == null || head == null)
        {
            return 0;
        }

        int entryLength = (head.IndexToLocFormat != 0) ? 4 : 2;
        int entryCount = locaRecord.Value.Length / entryLength;
        if (entryCount < 2)
        {
            return 0;
        }

        return (ushort)Math.Min(entryCount - 1, ushort.MaxValue);
    }

    /// <summary>
    /// Derives the most long entries "hmtx" could hold, from its own length. Every glyph past the
    /// last long entry carries a side bearing alone, so a conforming table is always at least four
    /// bytes per long entry - making its length divided by four a ceiling that never cuts into a
    /// count the table can actually back. Returns 0 when the font has no "hmtx" to size it from.
    /// </summary>
    private static ushort DeriveLongEntryLimit(SfntTableRecord? hmtxRecord, ushort numGlyphs)
    {
        if (hmtxRecord == null)
        {
            return 0;
        }

        return (ushort)Math.Min(hmtxRecord.Value.Length / 4, numGlyphs);
    }

    /// <summary>
    /// Resolves a single glyph's path on demand, caching the result on <see cref="SfntFont.Glyf"/>.
    /// Returns an empty path if <paramref name="font"/> has no "glyf" table.
    /// </summary>
    /// <param name="font">The font to resolve the glyph from.</param>
    /// <param name="gid">The glyph ID to resolve.</param>
    /// <param name="stream">The stream <paramref name="font"/> was read from.</param>
    /// <param name="matrix">Transform applied to every point of the resulting path.</param>
    public PdfPath ResolvePath(SfntFont font, int gid, ReadOnlyFontStream stream, in PdfMatrix matrix)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (font.Glyf == null || font.GlyfRecord == null)
        {
            return PdfPath.Empty;
        }

        ResolveLoca(font, font.Glyf, stream);

        return _glyfProcessor.ResolvePath(font.Glyf, gid, new SfntGlyfSource(stream, font.GlyfRecord.Value), matrix);
    }

    /// <summary>
    /// Returns the font's "hmtx" table, parsing it from <paramref name="stream"/> on first use, or null if the font
    /// has none.
    /// </summary>
    /// <param name="font">The font to get the table of.</param>
    /// <param name="stream">The stream <paramref name="font"/> was read from.</param>
    public SfntHmtx? GetHmtx(SfntFont font, ReadOnlyFontStream stream)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (font.Hmtx == null && font.HmtxRecord != null && font.Hhea != null && font.Maxp != null)
        {
            font.Hmtx = _hmtxProcessor.Read(stream.GetMemory(font.HmtxRecord.Value), font.Hhea.NumberOfHMetrics, font.Maxp.NumGlyphs);
        }

        return font.Hmtx;
    }

    /// <summary>
    /// Returns the font's mapping from glyph name to glyph ID, reading its "post" glyph names from
    /// <paramref name="stream"/> on first use, or null if the font has no "post" table or one without names.
    /// </summary>
    /// <param name="font">The font to get the mapping of.</param>
    /// <param name="stream">The stream <paramref name="font"/> was read from.</param>
    public IReadOnlyDictionary<PdfFontString, ushort>? GetNameToGid(SfntFont font, ReadOnlyFontStream stream)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (font.Post != null && !font.Post.IsNameToGidResolved && font.PostRecord != null)
        {
            font.Post.SetNameToGid(_postProcessor.ReadNameToGid(stream.GetMemory(font.PostRecord.Value)));
        }

        return font.Post?.NameToGid;
    }

    /// <summary>
    /// Resolves a character code to a glyph id via <paramref name="subtable"/> (one of <see cref="SfntFont.Cmap"/>'s
    /// subtables), parsing and caching its ranges on first query. Returns null if <paramref name="font"/>
    /// has no "cmap" table.
    /// </summary>
    /// <param name="font">The font <paramref name="subtable"/> belongs to.</param>
    /// <param name="subtable">The subtable to query.</param>
    /// <param name="code">The character code to resolve.</param>
    /// <param name="stream">The stream <paramref name="font"/> was read from.</param>
    public ushort? GetCmapGid(SfntFont font, SfntCmapSubtable subtable, int code, ReadOnlyFontStream stream)
    {
        if (font == null)
        {
            throw new ArgumentNullException(nameof(font));
        }

        if (font.CmapRecord == null)
        {
            return null;
        }

        return _cmapProcessor.GetGid(subtable, code, new SfntCmapSource(stream, font.CmapRecord.Value));
    }

    /// <summary>
    /// Parses the glyph ranges of <paramref name="glyf"/> from the font's "loca" table on first use.
    /// </summary>
    private void ResolveLoca(SfntFont font, SfntGlyf glyf, ReadOnlyFontStream stream)
    {
        if (!glyf.IsLocaResolved && font.LocaRecord != null && font.GlyfRecord != null && font.Head != null && font.Maxp != null)
        {
            glyf.SetLoca(_locaProcessor.Read(stream.GetMemory(font.LocaRecord.Value), font.Maxp.NumGlyphs, font.Head.IndexToLocFormat, font.GlyfRecord.Value.Length));
        }
    }
}
