using System;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
    /// <summary>
    /// Parses COD (Coding style default) marker segment.
    /// </summary>
    private static void ParseCodSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        JpxCodingStyle codingStyle = new()
        {
            Style = (JpxCodingStyleFlags)reader.ReadByte(),
            ProgressionOrder = (JpxProgressionOrder)reader.ReadByte(),
            NumberOfLayers = reader.ReadUInt16BE(),
            MultiComponentTransform = (JpxMultiComponentTransform)reader.ReadByte(),
            DecompositionLevels = reader.ReadByte(),
            CodeBlockWidth = ReadCodeBlockSize(ref reader),
            CodeBlockHeight = ReadCodeBlockSize(ref reader),
            CodeBlockStyle = (JpxCodeBlockStyles)reader.ReadByte(),
            Transform = (JpxWaveletTransform)reader.ReadByte()
        };

        // Parse precinct size parameters only if explicitly present (JPEG2000 spec: Scod bit 0)
        int remainingBytes = segmentLength - 2 - 10; // 2 for length, 10 for Scod, SGcod and SPcod
        bool hasPrecinctSizes = (codingStyle.Style & JpxCodingStyleFlags.PrecinctSizes) != 0;

        if (hasPrecinctSizes && remainingBytes > 0)
        {
            // Each byte represents precinct sizes for one resolution level
            // Number of resolution levels = decomposition levels + 1
            int expectedPrecinctSizes = codingStyle.DecompositionLevels + 1;
            int precinctSizesToRead = Math.Min(remainingBytes, expectedPrecinctSizes);

            var precinctSizeExponents = new byte[precinctSizesToRead];
            for (int i = 0; i < precinctSizesToRead; i++)
            {
                precinctSizeExponents[i] = reader.ReadByte();
            }

            codingStyle.PrecinctSizeExponents = precinctSizeExponents;

            // Skip any additional bytes (shouldn't happen in well-formed streams)
            int extraBytes = remainingBytes - precinctSizesToRead;
            if (extraBytes > 0)
            {
                reader.Skip(extraBytes);
            }
        }
        else if (remainingBytes > 0)
        {
            // Precinct sizes not defined (bit 0 of Scod is 0), skip remaining bytes
            reader.Skip(remainingBytes);
        }

        header.CodingStyle = codingStyle;
    }

    /// <summary>
    /// Parses COC (Coding style component) marker segment.
    /// </summary>
    private static void ParseCocSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        ushort componentIndex;

        if (header.ComponentCount < 257)
        {
            componentIndex = reader.ReadByte();
        }
        else
        {
            componentIndex = reader.ReadUInt16BE();
        }

        JpxCodingStyle codingStyle = new()
        {
            Style = (JpxCodingStyleFlags)reader.ReadByte(),
            DecompositionLevels = reader.ReadByte(),
            CodeBlockWidth = ReadCodeBlockSize(ref reader),
            CodeBlockHeight = ReadCodeBlockSize(ref reader),
            CodeBlockStyle = (JpxCodeBlockStyles)reader.ReadByte(),
            Transform = (JpxWaveletTransform)reader.ReadByte()
        };

        // Parse precinct size parameters only if explicitly present (JPEG2000 spec: Scod bit 0)
        int consumedBytes = (header.ComponentCount < 257) ? 7 : 8; // 1 or 2 for component + 6 for coding style
        int remainingBytes = segmentLength - 2 - consumedBytes;
        bool hasPrecinctSizes = (codingStyle.Style & JpxCodingStyleFlags.PrecinctSizes) != 0;

        if (hasPrecinctSizes && remainingBytes > 0)
        {
            // Each byte represents precinct sizes for one resolution level
            int expectedPrecinctSizes = codingStyle.DecompositionLevels + 1;
            int precinctSizesToRead = Math.Min(remainingBytes, expectedPrecinctSizes);

            var precinctSizeExponents = new byte[precinctSizesToRead];
            for (int i = 0; i < precinctSizesToRead; i++)
            {
                precinctSizeExponents[i] = reader.ReadByte();
            }

            codingStyle.PrecinctSizeExponents = precinctSizeExponents;

            // Skip any additional bytes
            int extraBytes = remainingBytes - precinctSizesToRead;
            if (extraBytes > 0)
            {
                reader.Skip(extraBytes);
            }
        }
        else if (remainingBytes > 0)
        {
            // Precinct sizes not defined, skip remaining bytes
            reader.Skip(remainingBytes);
        }

        if (componentIndex < header.ComponentCodingStyles.Length)
        {
            header.ComponentCodingStyles[componentIndex] = codingStyle;
        }
    }

    private static int ReadCodeBlockSize(ref JpxSpanReader reader)
    {
        // ITU-T T.800 Table A.18: the size is a power of two, given as its exponent minus 2
        return 1 << (reader.ReadByte() + 2);
    }
}
