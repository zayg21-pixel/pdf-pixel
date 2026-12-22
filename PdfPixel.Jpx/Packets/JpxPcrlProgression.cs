using System;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Position-Component-Resolution-Layer progression order.
/// </summary>
internal sealed class JpxPcrlProgression : IJpxProgression
{
    private readonly JpxHeader _header;

    public JpxPcrlProgression(JpxHeader header) => _header = header ?? throw new ArgumentNullException(nameof(header));

    /// <inheritdoc />
    public void AddPackets(JpxProgressionVolume volume, JpxPacketSequence packets)
    {
        JpxRectangle tileBounds = packets.TileBounds;
        (int stepX, int stepY) = JpxPositionProgression.ComputeStep(_header, volume.FirstComponent, volume.EndComponent - 1);

        if (stepX == 0 || stepY == 0)
        {
            return;
        }

        for (int y = tileBounds.Y; y < tileBounds.Bottom; y += stepY - (y % stepY))
        {
            for (int x = tileBounds.X; x < tileBounds.Right; x += stepX - (x % stepX))
            {
                for (int component = volume.FirstComponent; component < volume.EndComponent; component++)
                {
                    for (int resolution = volume.FirstResolution; resolution < volume.EndResolution; resolution++)
                    {
                        if (!JpxPositionProgression.TryGetPrecinctAt(
                            _header, tileBounds, component, resolution, x, y, out int precinctX, out int precinctY))
                        {
                            continue;
                        }

                        for (int layer = 0; layer < volume.EndLayer; layer++)
                        {
                            packets.Add(layer, resolution, component, precinctX, precinctY);
                        }
                    }
                }
            }
        }
    }
}
