namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Common utilities for packet enumeration across different progression orders.
/// </summary>
internal static class JpxPacketEnumerationHelper
{
    /// <summary>
    /// Counts the packets of the tile at <paramref name="tileBounds"/>: one per layer, component, resolution and
    /// precinct, the precincts of each component on its own sample grid.
    /// </summary>
    public static int CountPackets(JpxHeader header, JpxCodingStyle codingStyle, in JpxRectangle tileBounds)
    {
        int precinctCount = 0;

        for (int component = 0; component < header.ComponentCount; component++)
        {
            JpxRectangle tileComponentBounds = JpxBandGeometry.GetTileComponentBounds(tileBounds, header.Components[component]);
            JpxCodingStyle componentCodingStyle = header.GetComponentCodingStyle(component);

            for (int resolution = 0; resolution <= componentCodingStyle.DecompositionLevels; resolution++)
            {
                (int precinctsX, int precinctsY) = JpxPrecinctHelper.ComputePrecinctGrid(tileComponentBounds, resolution, componentCodingStyle);
                precinctCount += precinctsX * precinctsY;
            }
        }

        return codingStyle.NumberOfLayers * precinctCount;
    }
}
