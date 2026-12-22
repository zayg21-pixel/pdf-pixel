using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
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
            ParseMarkerSegment(marker, ref reader, header, tileIndex: null, comments);
        }

        header.Comments = comments;
        header.ApplyDefaultsToComponents();
        ParseTilePartHeaders(data, header.CodestreamOffset - initialOffset, header, comments);
    }

    /// <summary>
    /// Parses a single marker segment.
    /// </summary>
    private static void ParseMarkerSegment(
        ushort marker,
        ref JpxSpanReader reader,
        JpxHeader header,
        int? tileIndex,
        List<JpxComment> comments)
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
                    ParseComSegment(ref reader, tileIndex, comments);
                    break;
                }
            case JpxMarkers.PPM or JpxMarkers.PPT:
                {
                    ParsePacketHeadersSegment(ref reader, header);
                    break;
                }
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
    /// Parses COM (Comment) marker segment.
    /// </summary>
    private static void ParseComSegment(ref JpxSpanReader reader, int? tileIndex, List<JpxComment> comments)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        JpxComment comment = new()
        {
            Registration = (JpxCommentRegistration)reader.ReadUInt16BE(),
            TileIndex = tileIndex
        };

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
}
