using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads an SFNT container's header and table directory. Table-content interpretation
/// (cmap, glyf, CFF, ...) is handled by separate per-table processors.
/// </summary>
public class SfntContainerProcessor
{
    private const int HeaderLength = 12;
    private const int DirectoryEntryLength = 16;
    private const uint TtcTag = 0x74746366; // 'ttcf'
    private const int TtcHeaderLength = 12;

    private readonly ILogger<SfntContainerProcessor> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntContainerProcessor"/> class.
    /// </summary>
    /// <param name="logger">Logger used for structured diagnostics during parsing.</param>
    public SfntContainerProcessor(ILogger<SfntContainerProcessor> logger) => _logger = logger;

    /// <summary>
    /// Parses the sfnt header and table directory from <paramref name="stream"/>, at the given font
    /// index within a TrueType Collection ("ttcf") file - ignored if <paramref name="stream"/> is a
    /// plain (non-collection) sfnt file. Records every table's byte range without reading its content.
    /// Returns null if the header or directory does not fit within <paramref name="stream"/>; a single
    /// table whose range does not fit is left out of the container.
    /// </summary>
    public SfntContainer? Read(ReadOnlyFontStream stream, int ttcIndex) => Read(stream, AllTables, ttcIndex);

    /// <summary>
    /// Parses the sfnt header and table directory from <paramref name="stream"/>, recording the byte
    /// range of each table for which <paramref name="tableFilter"/> returns <see langword="true"/>,
    /// without reading its content. Returns null if the header or directory does not fit within
    /// <paramref name="stream"/>; a single table whose range does not fit is left out of the container.
    /// </summary>
    public SfntContainer? Read(ReadOnlyFontStream stream, Func<SfntTableTag, bool> tableFilter) => Read(stream, tableFilter, ttcIndex: 0);

    /// <summary>
    /// Parses the sfnt header and table directory from <paramref name="stream"/>, at the given font
    /// index within a TrueType Collection ("ttcf") file - ignored if <paramref name="stream"/> is a
    /// plain (non-collection) sfnt file. Records the byte range of each table for which
    /// <paramref name="tableFilter"/> returns <see langword="true"/>, without reading its content.
    /// Returns null if the header or directory does not fit within <paramref name="stream"/>; a single
    /// table whose range does not fit is left out of the container.
    /// </summary>
    public SfntContainer? Read(ReadOnlyFontStream stream, Func<SfntTableTag, bool> tableFilter, int ttcIndex)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        if (tableFilter == null)
        {
            throw new ArgumentNullException(nameof(tableFilter));
        }

        int headerStart = 0;
        if (stream.Length >= TtcHeaderLength)
        {
            SfntReader tagReader = new(stream.GetMemory(0, 4).Span);
            if (tagReader.ReadUInt32OrDefault() == TtcTag)
            {
                int? fontOffset = ReadTtcFontOffset(stream, ttcIndex);
                if (fontOffset == null)
                {
                    return null;
                }

                headerStart = fontOffset.Value;
            }
        }

        if (stream.Length < headerStart + HeaderLength)
        {
            _logger.LogWarning("Failed to read sfnt header: expected at least {ExpectedLength} bytes, got {ActualLength}.", headerStart + HeaderLength, stream.Length);
            return null;
        }

        SfntReader headerReader = new(stream.GetMemory(headerStart, HeaderLength).Span);
        uint version = headerReader.ReadUInt32OrDefault();
        ushort numTables = headerReader.ReadUInt16OrDefault();
        headerReader.Skip(6); // searchRange, entrySelector, rangeShift

        int directoryStart = headerStart + HeaderLength;
        long directoryEnd = directoryStart + ((long)numTables * DirectoryEntryLength);
        if (directoryEnd > stream.Length)
        {
            _logger.LogWarning("Failed to read sfnt table directory: {NumTables} tables need {DirectoryEnd} bytes, only {ActualLength} available.", numTables, directoryEnd, stream.Length);
            return null;
        }

        SfntReader directoryReader = new(stream.GetMemory(directoryStart, numTables * DirectoryEntryLength).Span);
        List<SfntTableRecord> tables = new(numTables);
        for (int tableIndex = 0; tableIndex < numTables; tableIndex++)
        {
            uint tagValue = directoryReader.ReadUInt32OrDefault();
            uint checkSum = directoryReader.ReadUInt32OrDefault();
            uint tableOffset = directoryReader.ReadUInt32OrDefault();
            uint tableLength = directoryReader.ReadUInt32OrDefault();
            SfntTableTag tag = new(tagValue);

            if (!tableFilter(tag))
            {
                continue;
            }

            if ((long)tableOffset + tableLength > stream.Length)
            {
                _logger.LogWarning(
                    "Skipped sfnt table '{Tag}': offset {Offset} + length {Length} exceeds font data length {ActualLength}.",
                    tag,
                    tableOffset,
                    tableLength,
                    stream.Length);
                continue;
            }

            tables.Add(new SfntTableRecord(tag, checkSum, (int)tableOffset, (int)tableLength));
        }

        return new SfntContainer(version, tables);
    }

    private static bool AllTables(SfntTableTag tag) => true;

    private int? ReadTtcFontOffset(ReadOnlyFontStream stream, int ttcIndex)
    {
        SfntReader ttcHeaderReader = new(stream.GetMemory(0, TtcHeaderLength).Span);
        ttcHeaderReader.Skip(8); // ttcTag, majorVersion, minorVersion
        uint numFonts = ttcHeaderReader.ReadUInt32OrDefault();

        if (ttcIndex < 0 || ttcIndex >= numFonts)
        {
            _logger.LogWarning("Failed to read TrueType Collection: index {TtcIndex} is out of range for {NumFonts} fonts.", ttcIndex, numFonts);
            return null;
        }

        long offsetEntryPosition = TtcHeaderLength + ((long)ttcIndex * 4);
        if (offsetEntryPosition + 4 > stream.Length)
        {
            _logger.LogWarning(
                "Failed to read TrueType Collection: offset table entry for index {TtcIndex} exceeds font data length {ActualLength}.",
                ttcIndex,
                stream.Length);
            return null;
        }

        SfntReader offsetReader = new(stream.GetMemory((int)offsetEntryPosition, 4).Span);
        return (int)offsetReader.ReadUInt32OrDefault();
    }
}
