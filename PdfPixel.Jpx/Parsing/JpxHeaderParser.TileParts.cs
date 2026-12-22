using PdfPixel.Jpx.Packets;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
    // SOT marker, segment length, tile index, tile-part length, index and count (ITU-T T.800 A.4.2)
    private const int SotMarkerSegmentLength = 12;

    /// <summary>
    /// Parses the tile-part headers of the codestream into the main header's <see cref="JpxHeader.HeadersByTile"/>
    /// and <see cref="JpxHeader.PacketHeadersByTile"/>.
    /// </summary>
    /// <param name="codestream">Codestream data starting at the SOC marker.</param>
    /// <param name="offset">Offset of the first SOT marker in the codestream.</param>
    /// <param name="header">The parsed main header.</param>
    /// <param name="comments">Comments of the codestream, to which those of the tile-part headers are added.</param>
    private static void ParseTilePartHeaders(
        in ReadOnlySpan<byte> codestream,
        int offset,
        JpxHeader header,
        List<JpxComment> comments)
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
        List<JpxPacketHeaderSegment>?[]? packetHeaderSegmentsByTile = null;
        JpxMainPacketHeaderReader? mainPacketHeaders = (header.PacketHeaderSegments == null)
            ? null
            : new JpxMainPacketHeaderReader(header.PacketHeaderSegments);
        JpxSpanReader reader = new(codestream);
        reader.SetPosition(offset);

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

            int contentOffset = reader.Position;
            reader.Skip((int)contentLength);

            JpxHeader tilePartHeader = ParseTilePartHeader(
                codestream.Slice(0, reader.Position),
                contentOffset,
                header.ComponentCount,
                tileIndex,
                comments);
            List<JpxPacketHeaderSegment>? packetHeaderSegments = (mainPacketHeaders == null)
                ? tilePartHeader.PacketHeaderSegments
                : mainPacketHeaders.ReadTilePart(codestream);

            if (tileIndex >= headersByTile.Length)
            {
                continue;
            }

            if (tilePartHeader.HasCodingParameters())
            {
                JpxHeader tileHeader = headersByTile[tileIndex] ?? header;
                headersByTile[tileIndex] = tileHeader.WithTilePartHeader(tilePartHeader);
            }

            if (packetHeaderSegments != null)
            {
                packetHeaderSegmentsByTile ??= new List<JpxPacketHeaderSegment>?[headersByTile.Length];
                List<JpxPacketHeaderSegment>? tileSegments = packetHeaderSegmentsByTile[tileIndex];

                if (tileSegments == null)
                {
                    packetHeaderSegmentsByTile[tileIndex] = packetHeaderSegments;
                }
                else
                {
                    tileSegments.AddRange(packetHeaderSegments);
                }
            }
        }

        header.HeadersByTile = headersByTile;

        if (packetHeaderSegmentsByTile != null)
        {
            header.PacketHeadersByTile = JoinSegmentsByTile(codestream, packetHeaderSegmentsByTile);
        }
    }

    /// <summary>
    /// Copies the packet headers of each tile from the codestream into one array.
    /// </summary>
    private static byte[]?[] JoinSegmentsByTile(
        in ReadOnlySpan<byte> codestream,
        List<JpxPacketHeaderSegment>?[] segmentsByTile)
    {
        var packetHeadersByTile = new byte[]?[segmentsByTile.Length];

        for (int tileIndex = 0; tileIndex < segmentsByTile.Length; tileIndex++)
        {
            List<JpxPacketHeaderSegment>? segments = segmentsByTile[tileIndex];

            if (segments == null)
            {
                continue;
            }

            int totalLength = 0;

            for (int index = 0; index < segments.Count; index++)
            {
                totalLength += segments[index].Length;
            }

            var packetHeaders = new byte[totalLength];
            int position = 0;

            for (int index = 0; index < segments.Count; index++)
            {
                JpxPacketHeaderSegment segment = segments[index];
                codestream.Slice(segment.Offset, segment.Length).CopyTo(packetHeaders.AsSpan(position));
                position += segment.Length;
            }

            packetHeadersByTile[tileIndex] = packetHeaders;
        }

        return packetHeadersByTile;
    }

    /// <summary>
    /// Parses the marker segments between the SOT segment and the SOD marker of a tile-part.
    /// </summary>
    /// <param name="codestream">Codestream data up to the end of the tile-part.</param>
    /// <param name="offset">Offset in the codestream of the first byte after the SOT segment.</param>
    /// <param name="componentCount">Number of components of the image.</param>
    /// <param name="tileIndex">Index of the tile of the tile-part.</param>
    /// <param name="comments">Comments of the codestream, to which those of the tile-part header are added.</param>
    private static JpxHeader ParseTilePartHeader(
        in ReadOnlySpan<byte> codestream,
        int offset,
        ushort componentCount,
        int tileIndex,
        List<JpxComment> comments)
    {
        JpxSpanReader reader = new(codestream);
        reader.SetPosition(offset);
        JpxHeader tilePartHeader = new()
        {
            ComponentCount = componentCount,
            ComponentCodingStyles = new JpxCodingStyle?[componentCount],
            ComponentQuantizations = new JpxQuantization?[componentCount]
        };

        while (reader.Remaining >= 2)
        {
            ushort marker = reader.ReadUInt16BE();

            if (marker == JpxMarkers.SOD)
            {
                break;
            }

            ParseMarkerSegment(marker, ref reader, tilePartHeader, tileIndex, comments);
        }

        tilePartHeader.ApplyDefaultsToComponents();

        return tilePartHeader;
    }

    /// <summary>
    /// Parses PPM or PPT (Packed packet headers) marker segment.
    /// </summary>
    private static void ParsePacketHeadersSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();
        byte segmentIndex = reader.ReadByte();

        JpxPacketHeaderSegment segment = new(segmentIndex, reader.Position, segmentLength - 3);
        reader.Skip(segment.Length);

        header.PacketHeaderSegments ??= new List<JpxPacketHeaderSegment>();
        List<JpxPacketHeaderSegment> segments = header.PacketHeaderSegments;
        int insertPosition = segments.Count;

        while (insertPosition > 0 && segments[insertPosition - 1].Index > segmentIndex)
        {
            insertPosition--;
        }

        segments.Insert(insertPosition, segment);
    }
}
