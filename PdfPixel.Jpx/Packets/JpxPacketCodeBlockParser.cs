using PdfPixel.Jpx.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Parses code-block data for pre-allocated JPEG 2000 (JPX) packets.
/// Packets must already have their coordinates (Layer, Resolution, Component, PrecinctX, PrecinctY) set.
/// This class enriches each packet with parsed code-block information.
/// </summary>
internal sealed class JpxPacketCodeBlockParser
{
    private readonly JpxHeader _header;
    private readonly JpxTileHeader _tileHeader;
    private readonly JpxPacketHeaderParser _headerParser;
    private readonly bool _hasSopMarkers;

    public JpxPacketCodeBlockParser(JpxHeader header, JpxTileHeader tileHeader)
    {
        _header = header ?? throw new ArgumentNullException(nameof(header));
        _tileHeader = tileHeader ?? throw new ArgumentNullException(nameof(tileHeader));
        _headerParser = new JpxPacketHeaderParser(header, tileHeader);
        _hasSopMarkers = header.CodingStyle != null
            && (header.CodingStyle.Style & JpxCodingStyleFlags.SopMarkers) != 0;
    }

    /// <summary>
    /// Parses every packet in <paramref name="packets"/>, accumulating each layer's
    /// entropy-coded bytes into the persistent code-blocks they belong to.
    /// </summary>
    /// <param name="packetData">Raw packet data to parse.</param>
    /// <param name="packetHeaders">The tile's packed packet headers, null when they are in the packet data.</param>
    /// <param name="packets">Packet coordinates in codestream order.</param>
    /// <returns>
    /// Every distinct code-block in the tile, each carrying the data accumulated across all its layers.
    /// </returns>
    public IReadOnlyList<JpxCodeBlock> ParseCodeBlocks(
        in ReadOnlySpan<byte> packetData,
        byte[]? packetHeaders,
        IReadOnlyList<JpxPacket> packets)
    {
        if (packetData.Length == 0 || packets.Count == 0)
        {
            return Array.Empty<JpxCodeBlock>();
        }

        ValidateHeader();

        JpxBitReader dataReader = new(packetData);

        if (packetHeaders == null)
        {
            // Each header precedes its body, so one reader advances through both
            for (int index = 0; index < packets.Count; index++)
            {
                ParseSinglePacket(ref dataReader, ref dataReader, packets[index]);
            }
        }
        else
        {
            JpxBitReader headerReader = new(packetHeaders);

            for (int index = 0; index < packets.Count; index++)
            {
                ParseSinglePacket(ref dataReader, ref headerReader, packets[index]);
            }
        }

        return _headerParser.CodeBlocks;
    }

    /// <summary>
    /// Parses a single packet, appending its layer contribution to the included code-blocks.
    /// </summary>
    private void ParseSinglePacket(ref JpxBitReader dataReader, ref JpxBitReader headerReader, JpxPacket packet)
    {
        if (_hasSopMarkers)
        {
            SkipSopMarker(ref dataReader);
        }

        ReadOnlySpan<JpxCodeBlock> includedBlocks = _headerParser.ParsePacketHeader(
            ref headerReader,
            packet.Layer,
            packet.Resolution,
            packet.Component,
            packet.PrecinctX,
            packet.PrecinctY);

        ParsePacketBody(ref dataReader, includedBlocks);
    }

    /// <summary>
    /// Skips the SOP marker segment (FF 91 00 04 and a 2-byte Nsop) where the packet has one: a coding style
    /// with SOP markers allows them before any packet and requires none (ITU-T T.800 A.8.1).
    /// </summary>
    private static void SkipSopMarker(ref JpxBitReader bitReader)
    {
        bitReader.ByteAlign();

        if (bitReader.IsAtMarker(JpxMarkers.SOP))
        {
            bitReader.ReadRawSpan(6);
        }
    }

    /// <summary>
    /// Parses the packet body to read and append raw code-block data.
    /// Per ITU-T T.800 B.10.7, code-block data immediately follows the packet header
    /// in the order code-blocks appeared in the header; the header parser leaves the
    /// reader byte-aligned at the start of the body. A code-block contributes one run of
    /// bytes per codeword segment the layer's passes were distributed over.
    /// </summary>
    private static void ParsePacketBody(ref JpxBitReader bitReader, in ReadOnlySpan<JpxCodeBlock> includedBlocks)
    {
        for (int i = 0; i < includedBlocks.Length; i++)
        {
            JpxCodeBlock block = includedBlocks[i];

            for (int segmentIndex = block.LayerFirstSegment; segmentIndex < block.SegmentCount; segmentIndex++)
            {
                int segmentLength = block.SegmentAt(segmentIndex).NewLength;

                if (segmentLength > 0 && bitReader.Remaining < segmentLength)
                {
                    break;
                }

                if (segmentLength > 0)
                {
                    block.AppendSegmentData(bitReader.ReadRawSpan(segmentLength));
                }

                block.CommitSegment(segmentIndex);
            }
        }
    }

    /// <summary>
    /// Validates that the header contains required information for packet parsing.
    /// </summary>
    private void ValidateHeader()
    {
        if (_header.CodingStyle == null)
        {
            throw new InvalidOperationException("JPX CodingStyle is required to parse packets.");
        }

        int layers = _header.CodingStyle.NumberOfLayers;
        int resolutions = _header.CodingStyle.DecompositionLevels;
        int components = _header.ComponentCount;

        if (layers <= 0 || resolutions < 0 || components <= 0)
        {
            throw new InvalidOperationException("Invalid JPX header values for packet enumeration.");
        }
    }
}
