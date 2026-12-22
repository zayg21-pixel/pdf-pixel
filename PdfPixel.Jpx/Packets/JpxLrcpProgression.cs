namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Layer-Resolution-Component-Position progression order.
/// </summary>
internal sealed class JpxLrcpProgression : IJpxProgression
{
    /// <inheritdoc />
    public void AddPackets(JpxProgressionVolume volume, JpxPacketSequence packets)
    {
        for (int layer = 0; layer < volume.EndLayer; layer++)
        {
            for (int resolution = volume.FirstResolution; resolution < volume.EndResolution; resolution++)
            {
                for (int component = volume.FirstComponent; component < volume.EndComponent; component++)
                {
                    int precinctsX = packets.GetPrecinctsHorizontal(component, resolution);
                    int precinctsY = packets.GetPrecinctsVertical(component, resolution);

                    for (int precinctY = 0; precinctY < precinctsY; precinctY++)
                    {
                        for (int precinctX = 0; precinctX < precinctsX; precinctX++)
                        {
                            packets.Add(layer, resolution, component, precinctX, precinctY);
                        }
                    }
                }
            }
        }
    }
}
