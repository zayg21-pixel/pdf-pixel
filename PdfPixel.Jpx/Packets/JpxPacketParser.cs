using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Parses the packets of a tile in the order its header gives: that of its POC segments, or of its COD.
/// </summary>
internal sealed class JpxPacketParser
{
    private readonly JpxHeader _header;
    private readonly JpxProgressionVolume[] _volumes;
    private readonly IJpxProgression[] _progressions;

    /// <summary>
    /// Creates a parser for the packets of the tiles coded with the specified header.
    /// </summary>
    /// <param name="header">Parsed JPX header.</param>
    public JpxPacketParser(JpxHeader header)
    {
        _header = header ?? throw new ArgumentNullException(nameof(header));

        if (header.CodingStyle == null)
        {
            throw new ArgumentException("Header must contain coding style information.", nameof(header));
        }

        _volumes = CreateVolumes(header, header.CodingStyle);
        _progressions = new IJpxProgression[_volumes.Length];

        for (int index = 0; index < _volumes.Length; index++)
        {
            _progressions[index] = JpxProgressionFactory.Create(_volumes[index].ProgressionOrder, header);
        }
    }

    /// <summary>
    /// Parses the tile's packets, accumulating each quality layer's entropy-coded bytes into the code-block
    /// it belongs to.
    /// </summary>
    /// <param name="packetData">Raw packet data from tile.</param>
    /// <param name="packetHeaders">The tile's packed packet headers, null when they are in the packet data.</param>
    /// <param name="tileHeader">Tile-specific header information.</param>
    /// <returns>
    /// Every distinct code-block in the tile, each carrying the data accumulated across all its layers.
    /// </returns>
    public IReadOnlyList<JpxCodeBlock> ParseCodeBlocks(
        in ReadOnlySpan<byte> packetData,
        byte[]? packetHeaders,
        JpxTileHeader tileHeader)
    {
        JpxPacketSequence packets = new(_header, JpxBandGeometry.GetTileBounds(_header, tileHeader.TileX, tileHeader.TileY));

        for (int index = 0; index < _volumes.Length; index++)
        {
            _progressions[index].AddPackets(_volumes[index], packets);
        }

        JpxPacketCodeBlockParser codeBlockParser = new(_header, tileHeader);

        return codeBlockParser.ParseCodeBlocks(packetData, packetHeaders, packets.Packets);
    }

    private static JpxProgressionVolume[] CreateVolumes(JpxHeader header, JpxCodingStyle codingStyle)
    {
        int resolutionCount = header.GetMaximumDecompositionLevels() + 1;

        if (header.ProgressionOrderChanges.Count == 0)
        {
            JpxProgressionVolume tileVolume = new()
            {
                ProgressionOrder = codingStyle.ProgressionOrder,
                EndResolution = resolutionCount,
                EndComponent = header.ComponentCount,
                EndLayer = codingStyle.NumberOfLayers
            };

            return new JpxProgressionVolume[] { tileVolume };
        }

        var volumes = new JpxProgressionVolume[header.ProgressionOrderChanges.Count];

        for (int index = 0; index < volumes.Length; index++)
        {
            JpxProgressionVolume change = header.ProgressionOrderChanges[index];

            volumes[index] = new JpxProgressionVolume
            {
                ProgressionOrder = change.ProgressionOrder,
                FirstResolution = change.FirstResolution,
                EndResolution = Math.Min(change.EndResolution, resolutionCount),
                FirstComponent = change.FirstComponent,
                EndComponent = Math.Min(change.EndComponent, header.ComponentCount),
                EndLayer = Math.Min(change.EndLayer, codingStyle.NumberOfLayers)
            };
        }

        return volumes;
    }
}
