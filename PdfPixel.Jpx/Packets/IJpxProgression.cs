namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Lists the packets of a tile in one progression order.
/// </summary>
internal interface IJpxProgression
{
    /// <summary>
    /// Adds the packets of <paramref name="volume"/> to <paramref name="packets"/> in this progression's order.
    /// </summary>
    /// <param name="volume">Resolutions, components and layers to add, within those of the tile.</param>
    /// <param name="packets">Packet sequence of the tile.</param>
    void AddPackets(JpxProgressionVolume volume, JpxPacketSequence packets);
}
