using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// The packets of a tile in codestream order, each present once (ITU-T T.800 B.12).
/// </summary>
internal sealed class JpxPacketSequence
{
    private readonly int _resolutionCount;

    // Per (component, resolution): index of its first precinct in _addedLayers, and its precinct grid
    private readonly int[] _firstPrecincts;
    private readonly int[] _precinctsHorizontal;
    private readonly int[] _precinctsVertical;

    // Per precinct: number of layers whose packets were added
    private readonly int[] _addedLayers;

    private readonly List<JpxPacket> _packets = [];

    public JpxPacketSequence(JpxHeader header, in JpxRectangle tileBounds)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        TileBounds = tileBounds;
        _resolutionCount = header.GetMaximumDecompositionLevels() + 1;
        _firstPrecincts = new int[header.ComponentCount * _resolutionCount];
        _precinctsHorizontal = new int[_firstPrecincts.Length];
        _precinctsVertical = new int[_firstPrecincts.Length];

        int precinctCount = 0;

        for (int component = 0; component < header.ComponentCount; component++)
        {
            JpxRectangle tileComponentBounds = JpxBandGeometry.GetTileComponentBounds(tileBounds, header.Components[component]);
            JpxCodingStyle codingStyle = header.GetComponentCodingStyle(component);

            for (int resolution = 0; resolution < _resolutionCount; resolution++)
            {
                (int precinctsX, int precinctsY) = JpxPrecinctHelper.ComputePrecinctGrid(tileComponentBounds, resolution, codingStyle);
                int index = GetResolutionIndex(component, resolution);
                _firstPrecincts[index] = precinctCount;
                _precinctsHorizontal[index] = precinctsX;
                _precinctsVertical[index] = precinctsY;
                precinctCount += precinctsX * precinctsY;
            }
        }

        _addedLayers = new int[precinctCount];
    }

    /// <summary>
    /// Gets the bounds of the tile on the reference grid.
    /// </summary>
    public JpxRectangle TileBounds { get; }

    /// <summary>
    /// Gets the packets added so far.
    /// </summary>
    public IReadOnlyList<JpxPacket> Packets => _packets;

    /// <summary>
    /// Returns the number of precinct columns of a component's resolution level.
    /// </summary>
    public int GetPrecinctsHorizontal(int component, int resolution) => _precinctsHorizontal[GetResolutionIndex(component, resolution)];

    /// <summary>
    /// Returns the number of precinct rows of a component's resolution level.
    /// </summary>
    public int GetPrecinctsVertical(int component, int resolution) => _precinctsVertical[GetResolutionIndex(component, resolution)];

    /// <summary>
    /// Adds a packet, unless the sequence already has it. The layers of a precinct are added in ascending order.
    /// </summary>
    public void Add(int layer, int resolution, int component, int precinctX, int precinctY)
    {
        int resolutionIndex = GetResolutionIndex(component, resolution);
        int precinctIndex = _firstPrecincts[resolutionIndex] + (precinctY * _precinctsHorizontal[resolutionIndex]) + precinctX;

        if (layer < _addedLayers[precinctIndex])
        {
            return;
        }

        _addedLayers[precinctIndex] = layer + 1;

        JpxPacket packet = new()
        {
            Layer = layer,
            Resolution = resolution,
            Component = component,
            PrecinctX = precinctX,
            PrecinctY = precinctY
        };

        _packets.Add(packet);
    }

    private int GetResolutionIndex(int component, int resolution) => (component * _resolutionCount) + resolution;
}
