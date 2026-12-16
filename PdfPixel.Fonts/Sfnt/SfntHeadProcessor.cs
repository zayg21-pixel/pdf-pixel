using Microsoft.Extensions.Logging;
using System;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Reads the binary form of the SFNT "head" table.
/// </summary>
public class SfntHeadProcessor
{
    private const int TableLength = 54;
    private const uint MagicNumber = 0x5F0F3CF5;

    private readonly ILogger<SfntHeadProcessor> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SfntHeadProcessor"/> class.
    /// </summary>
    /// <param name="logger">Logger used for structured diagnostics during parsing.</param>
    public SfntHeadProcessor(ILogger<SfntHeadProcessor> logger) => _logger = logger;

    /// <summary>
    /// Parses a "head" table from its raw content bytes. Returns null if it is shorter than the
    /// fixed 54-byte "head" table layout, or if its magic number does not match.
    /// </summary>
    public SfntHead? Read(in ReadOnlyMemory<byte> data)
    {
        if (data.Length < TableLength)
        {
            _logger.LogWarning("Failed to read 'head' table: expected at least {ExpectedLength} bytes, got {ActualLength}.", TableLength, data.Length);
            return null;
        }

        SfntReader reader = new(data.Span);

        int versionFixed = reader.ReadInt32OrDefault();
        int fontRevisionFixed = reader.ReadInt32OrDefault();
        reader.Skip(4); // checkSumAdjustment
        uint magicNumber = reader.ReadUInt32OrDefault();

        if (magicNumber != MagicNumber)
        {
            _logger.LogWarning("Failed to read 'head' table: magic number 0x{MagicNumber:X8} does not match expected 0x{ExpectedMagicNumber:X8}.", magicNumber, MagicNumber);
            return null;
        }

        return new SfntHead
        {
            Version = versionFixed / 65536f,
            FontRevision = fontRevisionFixed / 65536f,
            Flags = reader.ReadUInt16OrDefault(),
            UnitsPerEm = reader.ReadUInt16OrDefault(),
            Created = reader.ReadInt64OrDefault(),
            Modified = reader.ReadInt64OrDefault(),
            XMin = reader.ReadInt16OrDefault(),
            YMin = reader.ReadInt16OrDefault(),
            XMax = reader.ReadInt16OrDefault(),
            YMax = reader.ReadInt16OrDefault(),
            MacStyle = reader.ReadUInt16OrDefault(),
            LowestRecPpem = reader.ReadUInt16OrDefault(),
            FontDirectionHint = reader.ReadInt16OrDefault(),
            IndexToLocFormat = reader.ReadInt16OrDefault(),
            GlyphDataFormat = reader.ReadInt16OrDefault()
        };
    }
}
