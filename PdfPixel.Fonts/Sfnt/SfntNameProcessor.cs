using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads the binary form of the SFNT "name" table (format 0 only - format 1's additional
/// language-tag records are legacy and effectively unused in practice). Reading never fails: a header
/// too short to state a record count yields no records, just as a table that declares none does.
/// </summary>
public class SfntNameProcessor
{
    private const int HeaderLength = 6;
    private const int RecordLength = 12;

    private readonly ILogger<SfntNameProcessor> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntNameProcessor"/> class.
    /// </summary>
    /// <param name="logger">Logger used for structured diagnostics during parsing.</param>
    public SfntNameProcessor(ILogger<SfntNameProcessor> logger) => _logger = logger;

    /// <summary>
    /// Parses a "name" table from its raw content bytes. Never fails: a header too short to state a
    /// record count reads as stating none, and individual records that don't fit are skipped rather
    /// than failing the whole table - a name the font cannot back is better left out than guessed at.
    /// </summary>
    public SfntName Read(in ReadOnlyMemory<byte> data)
    {
        SfntReader headerReader = new(data.Span);
        headerReader.Skip(2); // format
        ushort recordCount = headerReader.ReadUInt16() ?? 0;
        ushort storageOffset = headerReader.ReadUInt16() ?? 0;

        List<SfntNameRecord> records = new(recordCount);
        for (int recordIndex = 0; recordIndex < recordCount; recordIndex++)
        {
            SfntReader recordReader = new(data.Span);
            int recordOffset = HeaderLength + (recordIndex * RecordLength);
            if (!recordReader.Seek(recordOffset))
            {
                _logger.LogWarning("Failed to read 'name' record {RecordIndex}: record offset {RecordOffset} is out of bounds.", recordIndex, recordOffset);
                break;
            }

            ushort platformId = recordReader.ReadUInt16() ?? 0;
            ushort encodingId = recordReader.ReadUInt16() ?? 0;
            ushort languageId = recordReader.ReadUInt16() ?? 0;
            ushort nameId = recordReader.ReadUInt16() ?? 0;
            ushort length = recordReader.ReadUInt16() ?? 0;
            ushort valueOffset = recordReader.ReadUInt16() ?? 0;

            if (!recordReader.IsValid)
            {
                _logger.LogWarning("Failed to read 'name' record {RecordIndex}: record is truncated.", recordIndex);
                break;
            }

            int valueStart = storageOffset + valueOffset;
            if (valueStart + length > data.Length)
            {
                _logger.LogWarning("Failed to read 'name' record {RecordIndex}: string bytes exceed table length.", recordIndex);
                continue;
            }

            ReadOnlyMemory<byte> value = data.Slice(valueStart, length);
            records.Add(new SfntNameRecord(platformId, encodingId, languageId, nameId, value));
        }

        return new SfntName { Records = records };
    }
}
