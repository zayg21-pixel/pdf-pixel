using PdfPixel.Jpx.Packets;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Jpx.Parsing;

/// <summary>
/// Parses JP2 file format boxes and main header marker segments into <see cref="JpxHeader"/> data.
/// </summary>
internal static class JpxHeaderParser
{
    private const uint JP2_SIGNATURE_BOX_SIZE = 12;

    // SOT marker, segment length, tile index, tile-part length, index and count (ITU-T T.800 A.4.2)
    private const int SotMarkerSegmentLength = 12;

    /// <summary>
    /// Parses JPEG 2000 header from the provided data.
    /// Automatically detects JP2 wrapper vs raw codestream format.
    /// </summary>
    public static JpxHeader Parse(in ReadOnlySpan<byte> data)
    {
        if (data.Length < 8)
        {
            throw new InvalidDataException("Insufficient data for JPEG 2000 header.");
        }

        JpxHeader header = new();
        List<JpxColorSpecification> colorSpecifications = [];
        List<JpxChannelDefinition> channelDefinitions = [];

        // Check if this is a JP2 file (with box structure) or raw codestream
        if (IsJp2Format(data))
        {
            ParseJp2Format(data, header, colorSpecifications, channelDefinitions);
        }
        else
        {
            header.IsRawCodestream = true;
            ParseRawCodestream(data, 0, header);
        }

        header.ColorSpecifications = colorSpecifications;
        header.ChannelDefinitions = channelDefinitions;

        return header;
    }

    /// <summary>
    /// Determines if the data represents JP2 format (with box structure).
    /// </summary>
    private static bool IsJp2Format(in ReadOnlySpan<byte> data)
    {
        if (data.Length < 12)
        {
            return false;
        }

        // Check for JP2 signature box: length=12, type="jP\0x20\0x20", data=0x0D0A870A
        uint boxLength = ReadUInt32BE(data);
        uint boxType = ReadUInt32BE(data.Slice(4));

        return boxLength == JP2_SIGNATURE_BOX_SIZE
            && boxType == JpxMarkers.JPEG2000_SIGNATURE;
    }

    /// <summary>
    /// Parses JP2 file format with box structure.
    /// </summary>
    private static void ParseJp2Format(
        in ReadOnlySpan<byte> data,
        JpxHeader header,
        List<JpxColorSpecification> colorSpecifications,
        List<JpxChannelDefinition> channelDefinitions)
    {
        JpxSpanReader reader = new(data);

        // Skip the signature box that was already validated in IsJp2Format
        reader.Skip(12); // JP2 signature box is always 12 bytes

        while (!reader.EndOfSpan)
        {
            if (reader.Remaining < 8)
            {
                break;
            }

            uint boxLength = reader.ReadUInt32BE();
            uint boxType = reader.ReadUInt32BE();

            uint contentLength;

            if (boxLength == 0)
            {
                // Box extends to the end of the file (ISO/IEC 15444-1 §I.2.2)
                contentLength = (uint)reader.Remaining;
            }
            else if (boxLength == 1)
            {
                // Extended 64-bit XLBox; read only lower 32 bits for simplicity
                if (reader.Remaining < 8)
                {
                    break;
                }

                reader.ReadUInt32BE(); // upper 32 bits (ignored; files this large are not supported)
                uint extendedLength = reader.ReadUInt32BE();
                contentLength = extendedLength - 16; // 16 = 4 (LBox) + 4 (TBox) + 8 (XLBox)
            }
            else
            {
                contentLength = boxLength - 8; // 8 = 4 (LBox) + 4 (TBox)
            }

            if (reader.Remaining < contentLength)
            {
                break;
            }

            switch (boxType)
            {
                case JpxMarkers.FILETYPE_BOX:
                    {
                        ParseFileTypeBox(reader.ReadBytes((int)contentLength), header);
                        break;
                    }
                case JpxMarkers.HEADER_BOX:
                    {
                        // jp2h is a superbox; parse its child boxes (ihdr, colr, etc.)
                        ParseJp2HeaderSuperBox(reader.ReadBytes((int)contentLength), header, colorSpecifications, channelDefinitions);
                        break;
                    }
                case JpxMarkers.CONTIGUOUS_CODESTREAM_BOX:
                    {
                        int codePosition = reader.Position;
                        header.CodestreamOffset = codePosition;
                        // Found the codestream - parse its header
                        ReadOnlySpan<byte> codestreamData = reader.ReadBytes((int)contentLength);
                        ParseRawCodestream(codestreamData, codePosition, header);
                        return; // We've found the codestream, we're done
                    }
                case JpxMarkers.COLOR_SPECIFICATION_BOX:
                    {
                        ParseColorSpecificationBox(reader.ReadBytes((int)contentLength), header, colorSpecifications);
                        break;
                    }
                default:
                    {
                        // Skip unknown boxes
                        reader.Skip((int)contentLength);
                        break;
                    }
            }
        }
    }

    /// <summary>
    /// Parses the JP2 Header superbox (jp2h) and its child boxes.
    /// Handles at minimum the Image Header Box (ihdr) and Color Specification Box (colr).
    /// </summary>
    private static void ParseJp2HeaderSuperBox(
        in ReadOnlySpan<byte> data,
        JpxHeader header,
        List<JpxColorSpecification> colorSpecifications,
        List<JpxChannelDefinition> channelDefinitions)
    {
        int offset = 0;

        while (offset + 8 <= data.Length)
        {
            uint subBoxLength = ReadUInt32BE(data.Slice(offset));
            uint subBoxType = ReadUInt32BE(data.Slice(offset + 4));

            uint subContentLength;

            if (subBoxLength == 0)
            {
                subContentLength = (uint)(data.Length - offset - 8);
            }
            else if (subBoxLength < 8)
            {
                // Malformed sub-box; stop parsing
                break;
            }
            else
            {
                subContentLength = subBoxLength - 8;
            }

            int subContentStart = offset + 8;

            if (subContentStart + subContentLength > data.Length)
            {
                break;
            }

            ReadOnlySpan<byte> subBoxContent = data.Slice(subContentStart, (int)subContentLength);

            switch (subBoxType)
            {
                case JpxMarkers.IMAGE_HEADER_BOX:
                    {
                        ParseImageHeaderBox(subBoxContent, header);
                        break;
                    }
                case JpxMarkers.COLOR_SPECIFICATION_BOX:
                    {
                        ParseColorSpecificationBox(subBoxContent, header, colorSpecifications);
                        break;
                    }
                case JpxMarkers.CHANNEL_DEFINITION_BOX:
                    {
                        ParseChannelDefinitionBox(subBoxContent, channelDefinitions);
                        break;
                    }
                // TODO: [MEDIUM] Parse the pclr and cmap boxes so palette-indexed images can be
                // expanded to their color components. Without them an indexed image's samples
                // are treated as color values rather than as palette entries.
                default:
                    break; // Skip unrecognised child boxes
            }

            offset = (subBoxLength == 0) ? data.Length : (int)(offset + subBoxLength);
        }
    }

    /// <summary>
    /// Parses the Image Header Box (ihdr) to extract image dimensions and component count.
    /// These values serve as a reliable fallback when the SIZ marker is not yet parsed.
    /// </summary>
    private static void ParseImageHeaderBox(in ReadOnlySpan<byte> data, JpxHeader header)
    {
        // ihdr content: Height (4) + Width (4) + Components (2) + BPC (1) + Compression (1) + CSunk (1) + IPR (1) = 14 bytes
        if (data.Length < 14)
        {
            return;
        }

        uint height = ReadUInt32BE(data);
        uint width = ReadUInt32BE(data.Slice(4));
        var componentCount = (ushort)(data[8] << 8 | data[9]);

        // Set dimensions from ihdr; the SIZ segment (if parsed) will overwrite these
        // with the reference-grid values, which are authoritative for decoding.
        if (header.Width == 0)
        {
            header.Width = width;
        }

        if (header.Height == 0)
        {
            header.Height = height;
        }

        if (header.ComponentCount == 0)
        {
            header.ComponentCount = componentCount;
        }
    }

    /// <summary>
    /// Parses raw JPEG 2000 codestream (without JP2 wrapper).
    /// </summary>
    private static void ParseRawCodestream(in ReadOnlySpan<byte> data, int initialOffset, JpxHeader header)
    {
        JpxSpanReader reader = new(data);
        List<JpxComment> comments = [];

        // Check for SOC marker
        ushort socMarker = reader.ReadUInt16BE();
        if (socMarker != JpxMarkers.SOC)
        {
            throw new InvalidDataException($"Expected SOC marker (0x{JpxMarkers.SOC:X4}), found 0x{socMarker:X4}.");
        }

        header.CodestreamOffset = initialOffset + 2; // After SOC marker

        // Parse main header segments until SOT or EOC
        while (!reader.EndOfSpan)
        {
            if (reader.Remaining < 2)
            {
                break;
            }

            ushort marker = reader.ReadUInt16BE();

            if (marker == JpxMarkers.SOT)
            {
                // Start of tile-part found, main header parsing complete
                header.CodestreamOffset = initialOffset + reader.Position - 2; // Include SOT marker
                break;
            }

            if (marker == JpxMarkers.EOC)
            {
                // End of codestream
                break;
            }

            if (marker == JpxMarkers.SIZ)
            {
                ParseSizSegment(ref reader, header);
                continue;
            }

            // Parse marker segment
            ParseMarkerSegment(marker, ref reader, header, comments);
        }

        header.Comments = comments;
        header.ApplyDefaultsToComponents();
        ParseTilePartHeaders(data.Slice(header.CodestreamOffset - initialOffset), header);
    }

    /// <summary>
    /// Parses the tile-part headers of the codestream into the main header's <see cref="JpxHeader.HeadersByTile"/>
    /// and <see cref="JpxHeader.PacketHeadersByTile"/>.
    /// </summary>
    /// <param name="data">Codestream data starting at the first SOT marker.</param>
    /// <param name="header">The parsed main header.</param>
    private static void ParseTilePartHeaders(in ReadOnlySpan<byte> data, JpxHeader header)
    {
        if (header.TileWidth == 0
            || header.TileHeight == 0
            || header.Width <= header.TileOriginX
            || header.Height <= header.TileOriginY)
        {
            return;
        }

        // The tile index of a SOT segment has 16 bits (ITU-T T.800 Table A.5)
        long tileCount = (long)JpxBandGeometry.GetTilesHorizontal(header) * JpxBandGeometry.GetTilesVertical(header);
        var headersByTile = new JpxHeader?[Math.Min(tileCount, ushort.MaxValue + 1)];
        var packetHeadersByTile = new byte[]?[headersByTile.Length];
        bool hasMainPacketHeaders = header.PacketHeaderSegments.Length > 0;
        List<byte[]> mainPacketHeaders = SplitByTilePart(JoinSegments(header.PacketHeaderSegments));
        int tilePartPosition = 0;
        JpxSpanReader reader = new(data);

        while (reader.Remaining >= SotMarkerSegmentLength)
        {
            ushort marker = reader.PeekUInt16BE();

            if (marker == JpxMarkers.EOC)
            {
                break;
            }

            if (marker != JpxMarkers.SOT)
            {
                // Skip unexpected bytes
                reader.Skip(1);
                continue;
            }

            reader.Skip(4); // SOT marker and segment length
            int tileIndex = reader.ReadUInt16BE();
            uint tilePartLength = reader.ReadUInt32BE();
            reader.Skip(2); // Tile-part index and count

            long contentLength = (long)tilePartLength - SotMarkerSegmentLength;

            if (contentLength <= 0 || contentLength > reader.Remaining)
            {
                break;
            }

            JpxHeader tilePartHeader = ParseTilePartHeader(reader.ReadBytes((int)contentLength), header.ComponentCount);

            if (tileIndex < headersByTile.Length)
            {
                if (tilePartHeader.HasCodingParameters())
                {
                    JpxHeader tileHeader = headersByTile[tileIndex] ?? header;
                    headersByTile[tileIndex] = tileHeader.WithTilePartHeader(tilePartHeader);
                }

                if (hasMainPacketHeaders || tilePartHeader.PacketHeaderSegments.Length > 0)
                {
                    byte[] tilePartPacketHeaders = JoinSegments(tilePartHeader.PacketHeaderSegments);

                    if (tilePartPosition < mainPacketHeaders.Count)
                    {
                        tilePartPacketHeaders = mainPacketHeaders[tilePartPosition];
                    }

                    byte[] tilePacketHeaders = packetHeadersByTile[tileIndex] ?? Array.Empty<byte>();
                    packetHeadersByTile[tileIndex] = [.. tilePacketHeaders, .. tilePartPacketHeaders];
                }
            }

            tilePartPosition++;
        }

        header.HeadersByTile = headersByTile;
        header.PacketHeadersByTile = packetHeadersByTile;
    }

    /// <summary>
    /// Joins the content of the PPM or PPT segments of a header in the order of their indices.
    /// </summary>
    private static byte[] JoinSegments(byte[]?[] segments)
    {
        List<byte> content = [];

        for (int index = 0; index < segments.Length; index++)
        {
            byte[]? segment = segments[index];

            if (segment != null)
            {
                content.AddRange(segment);
            }
        }

        return content.ToArray();
    }

    /// <summary>
    /// Splits the joined content of the PPM segments into the packet headers of each tile-part, in codestream order:
    /// each has its length in 4 bytes before it (ITU-T T.800 A.7.4).
    /// </summary>
    private static List<byte[]> SplitByTilePart(in ReadOnlySpan<byte> content)
    {
        List<byte[]> packetHeaders = [];
        JpxSpanReader reader = new(content);

        while (reader.Remaining >= 4)
        {
            uint length = reader.ReadUInt32BE();
            packetHeaders.Add(reader.ReadBytes((int)Math.Min(length, reader.Remaining)).ToArray());
        }

        return packetHeaders;
    }

    /// <summary>
    /// Parses the marker segments between the SOT segment and the SOD marker of a tile-part.
    /// </summary>
    private static JpxHeader ParseTilePartHeader(in ReadOnlySpan<byte> data, ushort componentCount)
    {
        JpxSpanReader reader = new(data);
        JpxHeader tilePartHeader = new()
        {
            ComponentCount = componentCount,
            ComponentCodingStyles = new JpxCodingStyle?[componentCount],
            ComponentQuantizations = new JpxQuantization?[componentCount]
        };
        List<JpxComment> comments = [];

        while (reader.Remaining >= 2)
        {
            ushort marker = reader.ReadUInt16BE();

            if (marker == JpxMarkers.SOD)
            {
                break;
            }

            ParseMarkerSegment(marker, ref reader, tilePartHeader, comments);
        }

        tilePartHeader.Comments = comments;
        tilePartHeader.ApplyDefaultsToComponents();

        return tilePartHeader;
    }

    /// <summary>
    /// Parses a single marker segment.
    /// </summary>
    private static void ParseMarkerSegment(ushort marker, ref JpxSpanReader reader, JpxHeader header, List<JpxComment> comments)
    {
        switch (marker)
        {
            case JpxMarkers.COD:
                {
                    ParseCodSegment(ref reader, header);
                    break;
                }
            case JpxMarkers.QCD:
                {
                    ParseQcdSegment(ref reader, header);
                    break;
                }
            case JpxMarkers.COC:
                {
                    ParseCocSegment(ref reader, header);
                    break;
                }
            case JpxMarkers.QCC:
                {
                    ParseQccSegment(ref reader, header);
                    break;
                }
            case JpxMarkers.POC:
                {
                    ParsePocSegment(ref reader, header);
                    break;
                }
            case JpxMarkers.COM:
                {
                    ParseComSegment(ref reader, header, comments);
                    break;
                }
            case JpxMarkers.PPM or JpxMarkers.PPT:
                {
                    ParsePacketHeadersSegment(ref reader, header);
                    break;
                }
            // TODO: [HIGH] Parse PPM and PPT (packed packet headers). Skipping them leaves the
            // headers where the packet bodies are expected, which desynchronises the whole tile.
            // TODO: [MEDIUM] Parse and apply RGN (region of interest). Skipping it leaves the
            // upshifted coefficients inside the region scaled wrongly.
            default:
                {
                    // Skip unknown markers with length
                    if (JpxMarkers.IsFunctionalMarker(marker)
                        || JpxMarkers.IsInformationalMarker(marker)
                        || JpxMarkers.IsPointerMarker(marker))
                    {
                        SkipSegmentWithLength(ref reader);
                    }

                    break;
                }
        }
    }

    /// <summary>
    /// Parses SIZ (Image and tile size) marker segment.
    /// </summary>
    private static void ParseSizSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        // consume Segment length
        reader.ReadUInt16BE();
        header.Profile = reader.ReadUInt16BE();
        header.Width = reader.ReadUInt32BE();
        header.Height = reader.ReadUInt32BE();
        header.OriginX = reader.ReadUInt32BE();
        header.OriginY = reader.ReadUInt32BE();
        header.TileWidth = reader.ReadUInt32BE();
        header.TileHeight = reader.ReadUInt32BE();
        header.TileOriginX = reader.ReadUInt32BE();
        header.TileOriginY = reader.ReadUInt32BE();
        header.ComponentCount = reader.ReadUInt16BE();

        // Parse component parameters
        var components = new JpxComponent[header.ComponentCount];
        for (int i = 0; i < header.ComponentCount; i++)
        {
            JpxComponent component = new()
            {
                SamplePrecision = reader.ReadByte(),
                HorizontalSeparation = reader.ReadByte(),
                VerticalSeparation = reader.ReadByte()
            };
            components[i] = component;
        }

        header.Components = components;
        header.ComponentCodingStyles = new JpxCodingStyle?[header.ComponentCount];
        header.ComponentQuantizations = new JpxQuantization?[header.ComponentCount];
    }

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
    /// Parses QCD (Quantization default) marker segment.
    /// </summary>
    private static void ParseQcdSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        JpxQuantization quantization = ReadQuantizationStyle(ref reader);

        int remainingBytes = segmentLength - 2 - 1; // 2 for length, 1 for style

        // Parse step sizes based on quantization type
        if (quantization.QuantizationType == JpxQuantizationType.None)
        {
            // No quantization - step sizes are 8-bit exponents
            List<ushort> stepSizes = [];
            for (int i = 0; i < remainingBytes; i++)
            {
                stepSizes.Add((ushort)(reader.ReadByte() << 8)); // Exponent in upper 8 bits
            }

            quantization.StepSizes = stepSizes.ToArray();
        }
        else
        {
            // Scalar quantization - step sizes are 16-bit values
            int numStepSizes = remainingBytes / 2;
            var stepSizes = new ushort[numStepSizes];
            for (int i = 0; i < numStepSizes; i++)
            {
                stepSizes[i] = reader.ReadUInt16BE();
            }

            quantization.StepSizes = stepSizes;

            // Skip any odd remaining byte
            if (remainingBytes % 2 == 1)
            {
                reader.Skip(1);
            }
        }

        header.Quantization = quantization;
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

    /// <summary>
    /// Parses QCC (Quantization component) marker segment.
    /// </summary>
    private static void ParseQccSegment(ref JpxSpanReader reader, JpxHeader header)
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

        JpxQuantization quantization = ReadQuantizationStyle(ref reader);

        int consumedBytes = ((header.ComponentCount < 257) ? 1 : 2) + 1; // Component index + style
        int remainingBytes = segmentLength - 2 - consumedBytes;

        // Parse step sizes (similar to QCD)
        if (quantization.QuantizationType == JpxQuantizationType.None)
        {
            List<ushort> stepSizes = [];
            for (int i = 0; i < remainingBytes; i++)
            {
                stepSizes.Add((ushort)(reader.ReadByte() << 8));
            }

            quantization.StepSizes = stepSizes.ToArray();
        }
        else
        {
            int numStepSizes = remainingBytes / 2;
            var stepSizes = new ushort[numStepSizes];
            for (int i = 0; i < numStepSizes; i++)
            {
                stepSizes[i] = reader.ReadUInt16BE();
            }

            quantization.StepSizes = stepSizes;

            if (remainingBytes % 2 == 1)
            {
                reader.Skip(1);
            }
        }

        if (componentIndex < header.ComponentQuantizations.Length)
        {
            header.ComponentQuantizations[componentIndex] = quantization;
        }
    }

    private static JpxQuantization ReadQuantizationStyle(ref JpxSpanReader reader)
    {
        // ITU-T T.800 Table A.28: bits 0-4 = quantization type, bits 5-7 = guard bits
        byte style = reader.ReadByte();

        return new JpxQuantization
        {
            QuantizationType = (JpxQuantizationType)(style & 0x1F),
            GuardBits = style >> 5
        };
    }

    /// <summary>
    /// Parses POC (Progression order change) marker segment.
    /// </summary>
    private static void ParsePocSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        // ITU-T T.800 A.6.6: component indices take 1 byte below 257 components, and 2 otherwise
        bool hasByteComponents = header.ComponentCount < 257;
        int progressionLength = hasByteComponents ? 7 : 9;
        int remainingBytes = segmentLength - 2;
        List<JpxProgressionVolume> progressions = [.. header.ProgressionOrderChanges];

        while (remainingBytes >= progressionLength)
        {
            int firstResolution = reader.ReadByte();
            int firstComponent = hasByteComponents ? reader.ReadByte() : reader.ReadUInt16BE();
            int endLayer = reader.ReadUInt16BE();
            int endResolution = reader.ReadByte();
            int endComponent = hasByteComponents ? reader.ReadByte() : reader.ReadUInt16BE();

            JpxProgressionVolume progression = new()
            {
                ProgressionOrder = (JpxProgressionOrder)reader.ReadByte(),
                FirstResolution = firstResolution,
                EndResolution = endResolution,
                FirstComponent = firstComponent,
                EndComponent = (endComponent == 0) ? 256 : endComponent, // ITU-T T.800 Table A.32: 0 is interpreted as 256
                EndLayer = endLayer
            };

            progressions.Add(progression);
            remainingBytes -= progressionLength;
        }

        if (remainingBytes > 0)
        {
            reader.Skip(remainingBytes);
        }

        header.ProgressionOrderChanges = progressions;
    }

    /// <summary>
    /// Parses PPM or PPT (Packed packet headers) marker segment.
    /// </summary>
    private static void ParsePacketHeadersSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();
        byte segmentIndex = reader.ReadByte();

        if (header.PacketHeaderSegments.Length == 0)
        {
            header.PacketHeaderSegments = new byte[]?[byte.MaxValue + 1];
        }

        header.PacketHeaderSegments[segmentIndex] = reader.ReadBytes(segmentLength - 3).ToArray();
    }

    /// <summary>
    /// Parses COM (Comment) marker segment.
    /// </summary>
    private static void ParseComSegment(ref JpxSpanReader reader, JpxHeader header, List<JpxComment> comments)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        JpxComment comment = new() { Registration = (JpxCommentRegistration)reader.ReadUInt16BE() };

        int dataLength = segmentLength - 2 - 2; // Minus length field and registration field
        if (dataLength > 0)
        {
            comment.Data = reader.ReadBytes(dataLength).ToArray();
        }
        else
        {
            comment.Data = Array.Empty<byte>();
        }

        comments.Add(comment);
        header.HasComments = true;
    }

    /// <summary>
    /// Parses the Channel Definition box (cdef) to identify which components carry
    /// color or alpha/opacity data (ISO/IEC 15444-1 Table I-11).
    /// </summary>
    private static void ParseChannelDefinitionBox(in ReadOnlySpan<byte> data, List<JpxChannelDefinition> channelDefinitions)
    {
        // cdef content: N (2 bytes) followed by N × 3 × 2-byte entries (i, typ, asoc)
        if (data.Length < 2)
        {
            return;
        }

        int channelCount = (data[0] << 8) | data[1];
        int requiredBytes = 2 + (channelCount * 6);

        if (data.Length < requiredBytes)
        {
            return;
        }

        for (int i = 0; i < channelCount; i++)
        {
            int offset = 2 + (i * 6);
            JpxChannelDefinition definition = new()
            {
                ComponentIndex = (ushort)((data[offset] << 8) | data[offset + 1]),
                ChannelType    = (JpxChannelType)((data[offset + 2] << 8) | data[offset + 3]),
                Association    = (ushort)((data[offset + 4] << 8) | data[offset + 5])
            };

            channelDefinitions.Add(definition);
        }
    }

    /// <summary>
    /// Parses color specification box from JP2 format.
    /// </summary>
    private static void ParseColorSpecificationBox(in ReadOnlySpan<byte> data, JpxHeader header, List<JpxColorSpecification> colorSpecifications)
    {
        if (data.Length < 3)
        {
            return;
        }

        JpxColorSpecification colorSpec = new()
        {
            Method = (JpxColorSpecificationMethod)data[0],
            Precedence = (sbyte)data[1],
            Approximation = (JpxColorApproximation)data[2]
        };

        switch (colorSpec.Method)
        {
            case JpxColorSpecificationMethod.Enumerated:
            {
                if (data.Length >= 7)
                {
                    colorSpec.EnumeratedColorSpace = (JpxEnumeratedColorSpace)ReadUInt32BE(data.Slice(3));
                }

                if (colorSpec.EnumeratedColorSpace == JpxEnumeratedColorSpace.CieLab && data.Length >= 35)
                {
                    colorSpec.LabParameters = ParseLabParameters(data.Slice(7, 28));
                }

                break;
            }
            case JpxColorSpecificationMethod.RestrictedIcc:
            case JpxColorSpecificationMethod.AnyIcc:
            {
                if (data.Length > 3)
                {
                    colorSpec.IccProfile = data.Slice(3).ToArray();
                }

                break;
            }
            default:
            {
                break;
            }
        }

        colorSpecifications.Add(colorSpec);
        header.HasColorSpecification = true;
    }

    /// <summary>
    /// Parses the enumerated parameters of a CIELab color specification: six ranges and offsets, then the illuminant.
    /// </summary>
    private static JpxLabParameters ParseLabParameters(in ReadOnlySpan<byte> data)
    {
        uint illuminant = ReadUInt32BE(data.Slice(24));
        JpxLabParameters parameters = new()
        {
            RangeL = ReadUInt32BE(data),
            OffsetL = ReadUInt32BE(data.Slice(4)),
            RangeA = ReadUInt32BE(data.Slice(8)),
            OffsetA = ReadUInt32BE(data.Slice(12)),
            RangeB = ReadUInt32BE(data.Slice(16)),
            OffsetB = ReadUInt32BE(data.Slice(20))
        };

        if ((illuminant & 0xFFFF0000) == (uint)JpxIlluminant.ColorTemperature)
        {
            parameters.Illuminant = JpxIlluminant.ColorTemperature;
            parameters.ColorTemperature = (ushort)(illuminant & 0xFFFF);
        }
        else
        {
            parameters.Illuminant = (JpxIlluminant)illuminant;
        }

        return parameters;
    }

    /// <summary>
    /// Parses file type box from JP2 format.
    /// </summary>
    private static void ParseFileTypeBox(in ReadOnlySpan<byte> data, JpxHeader header)
    {
        if (data.Length < 8)
        {
            return; // Need at least brand (4 bytes) + minor version (4 bytes)
        }

        // Extract brand (4 bytes)
        header.Brand = System.Text.Encoding.ASCII.GetString(data.Slice(0, 4).ToArray());

        // Extract minor version (4 bytes, big-endian)
        header.MinorVersion = ReadUInt32BE(data.Slice(4));

        // Extract compatible brands (remaining bytes in groups of 4)
        List<string> compatibleBrands = [];
        for (int i = 8; i < data.Length; i += 4)
        {
            if (i + 4 <= data.Length)
            {
                string compatibleBrand = System.Text.Encoding.ASCII.GetString(data.Slice(i, 4).ToArray());
                string trimmedBrand = compatibleBrand.Trim('\0', ' ');
                if (!string.IsNullOrWhiteSpace(trimmedBrand))
                {
                    compatibleBrands.Add(trimmedBrand);
                }
            }
        }

        header.CompatibleBrands = compatibleBrands;
    }

    /// <summary>
    /// Skips a segment that has a length field.
    /// </summary>
    private static void SkipSegmentWithLength(ref JpxSpanReader reader)
    {
        if (reader.Remaining < 2)
        {
            return;
        }

        ushort segmentLength = reader.ReadUInt16BE();
        int skipBytes = segmentLength - 2; // Minus the length field itself

        if (skipBytes > 0 && reader.Remaining >= skipBytes)
        {
            reader.Skip(skipBytes);
        }
    }

    /// <summary>
    /// Reads a 32-bit big-endian unsigned integer from the span.
    /// </summary>
    private static uint ReadUInt32BE(in ReadOnlySpan<byte> span) => (uint)(span[0] << 24 | span[1] << 16 | span[2] << 8 | span[3]);
}
