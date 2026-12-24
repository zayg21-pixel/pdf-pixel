using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
    private const uint JP2_SIGNATURE_BOX_SIZE = 12;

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
                        ParseColorSpecificationBox(reader.ReadBytes((int)contentLength), colorSpecifications);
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
    /// Parses the JP2 Header superbox (jp2h) and its child boxes.
    /// Handles the Image Header (ihdr), Color Specification (colr), Palette (pclr), Component Mapping (cmap) and
    /// Channel Definition (cdef) boxes.
    /// </summary>
    private static void ParseJp2HeaderSuperBox(
        in ReadOnlySpan<byte> data,
        JpxHeader header,
        List<JpxColorSpecification> colorSpecifications,
        List<JpxChannelDefinition> channelDefinitions)
    {
        int offset = 0;
        JpxPaletteColumn[] paletteColumns = [];
        ReadOnlySpan<byte> componentMapping = default;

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
                        ParseColorSpecificationBox(subBoxContent, colorSpecifications);
                        break;
                    }
                case JpxMarkers.CHANNEL_DEFINITION_BOX:
                    {
                        ParseChannelDefinitionBox(subBoxContent, channelDefinitions);
                        break;
                    }
                case JpxMarkers.PALETTE_BOX:
                    {
                        paletteColumns = ParsePaletteBox(subBoxContent);
                        break;
                    }
                case JpxMarkers.COMPONENT_MAPPING_BOX:
                    {
                        componentMapping = subBoxContent;
                        break;
                    }
                default:
                    break; // Skip unrecognised child boxes
            }

            offset = (subBoxLength == 0) ? data.Length : (int)(offset + subBoxLength);
        }

        // A palette is applied through the component mapping only, and neither box stands without the other.
        if (paletteColumns.Length > 0)
        {
            header.ChannelMappings = ParseComponentMappingBox(componentMapping, paletteColumns);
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
    /// Parses color specification box from JP2 format.
    /// </summary>
    private static void ParseColorSpecificationBox(in ReadOnlySpan<byte> data, List<JpxColorSpecification> colorSpecifications)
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
    /// Parses the Channel Definition box (cdef) to identify which channels carry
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
                ChannelIndex = (ushort)((data[offset] << 8) | data[offset + 1]),
                ChannelType  = (JpxChannelType)((data[offset + 2] << 8) | data[offset + 3]),
                Association  = (ushort)((data[offset + 4] << 8) | data[offset + 5])
            };

            channelDefinitions.Add(definition);
        }
    }

    /// <summary>
    /// Reads a 32-bit big-endian unsigned integer from the span.
    /// </summary>
    private static uint ReadUInt32BE(in ReadOnlySpan<byte> span) => (uint)(span[0] << 24 | span[1] << 16 | span[2] << 8 | span[3]);
}
