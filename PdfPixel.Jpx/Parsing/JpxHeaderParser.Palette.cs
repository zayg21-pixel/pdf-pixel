using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
    private const int MaximumPalettePrecision = 38;
    private const int ComponentMappingEntrySize = 4;

    /// <summary>
    /// Parses the Palette box (pclr, ISO/IEC 15444-1 I.5.3.4) into its columns: none when the box is malformed.
    /// </summary>
    private static JpxPaletteColumn[] ParsePaletteBox(in ReadOnlySpan<byte> data)
    {
        // pclr content: NE (2) + NPC (1) + NPC x B (1), then NE entries of one value per column
        if (data.Length < 3)
        {
            return Array.Empty<JpxPaletteColumn>();
        }

        int entryCount = (data[0] << 8) | data[1];
        int columnCount = data[2];
        int entriesOffset = 3 + columnCount;

        if (entryCount == 0 || data.Length < entriesOffset)
        {
            return Array.Empty<JpxPaletteColumn>();
        }

        ReadOnlySpan<byte> columnDepths = data.Slice(3, columnCount);
        int entrySize = 0;

        foreach (byte columnDepth in columnDepths)
        {
            int precisionBits = (columnDepth & 0x7F) + 1;

            if (precisionBits > MaximumPalettePrecision)
            {
                return Array.Empty<JpxPaletteColumn>();
            }

            entrySize += (precisionBits + 7) / 8;
        }

        if (data.Length < entriesOffset + (entryCount * entrySize))
        {
            return Array.Empty<JpxPaletteColumn>();
        }

        var columns = new JpxPaletteColumn[columnCount];
        int columnOffset = entriesOffset;

        for (int column = 0; column < columnCount; column++)
        {
            int precisionBits = (columnDepths[column] & 0x7F) + 1;
            bool isSigned = (columnDepths[column] & 0x80) != 0;
            int valueSize = (precisionBits + 7) / 8;
            var values = new long[entryCount];

            for (int entry = 0; entry < entryCount; entry++)
            {
                values[entry] = ReadPaletteValue(data.Slice(columnOffset + (entry * entrySize), valueSize), precisionBits, isSigned);
            }

            columns[column] = new JpxPaletteColumn(precisionBits, isSigned, values);
            columnOffset += valueSize;
        }

        return columns;
    }

    /// <summary>
    /// Reads a palette value from the low-order <paramref name="precisionBits"/> of a big-endian field.
    /// </summary>
    private static long ReadPaletteValue(in ReadOnlySpan<byte> field, int precisionBits, bool isSigned)
    {
        ulong value = 0;

        foreach (byte fieldByte in field)
        {
            value = (value << 8) | fieldByte;
        }

        int unusedBits = 64 - precisionBits;

        if (isSigned)
        {
            return (long)(value << unusedBits) >> unusedBits;
        }
        else
        {
            return (long)((value << unusedBits) >> unusedBits);
        }
    }

    /// <summary>
    /// Parses the Component Mapping box (cmap, ISO/IEC 15444-1 I.5.3.5) into one mapping per channel: none when the box
    /// is malformed or names a column <paramref name="paletteColumns"/> does not have.
    /// </summary>
    private static JpxChannelMapping[] ParseComponentMappingBox(in ReadOnlySpan<byte> data, JpxPaletteColumn[] paletteColumns)
    {
        // cmap content: one CMP (2) + MTYP (1) + PCOL (1) entry per channel
        var mappings = new JpxChannelMapping[data.Length / ComponentMappingEntrySize];

        for (int channel = 0; channel < mappings.Length; channel++)
        {
            ReadOnlySpan<byte> entry = data.Slice(channel * ComponentMappingEntrySize, ComponentMappingEntrySize);
            int componentIndex = (entry[0] << 8) | entry[1];
            int mappingType = entry[2];
            int columnIndex = entry[3];

            if (mappingType == 0)
            {
                mappings[channel] = new JpxChannelMapping(componentIndex, paletteColumn: null);
            }
            else if (mappingType == 1 && columnIndex < paletteColumns.Length)
            {
                mappings[channel] = new JpxChannelMapping(componentIndex, paletteColumns[columnIndex]);
            }
            else
            {
                return Array.Empty<JpxChannelMapping>();
            }
        }

        return mappings;
    }

    /// <summary>
    /// Returns <paramref name="mappings"/>, or component i as channel i when there are none or one names a component
    /// outside the <paramref name="componentCount"/> of the codestream.
    /// </summary>
    private static IReadOnlyList<JpxChannelMapping> ResolveChannelMappings(IReadOnlyList<JpxChannelMapping> mappings, int componentCount)
    {
        bool isUsable = mappings.Count > 0;

        foreach (JpxChannelMapping mapping in mappings)
        {
            isUsable = isUsable && mapping.ComponentIndex < componentCount;
        }

        if (isUsable)
        {
            return mappings;
        }

        return JpxHeader.CreateDirectMappings(componentCount);
    }
}
