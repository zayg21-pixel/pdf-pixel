using System;

namespace PdfPixel.Jpx.Packets;

/// <summary>
/// Factory for creating progressions based on progression order.
/// </summary>
internal static class JpxProgressionFactory
{
    /// <summary>
    /// Creates the progression of the specified progression order.
    /// </summary>
    /// <param name="progressionOrder">JPEG2000 progression order.</param>
    /// <param name="header">JPX header containing coding parameters.</param>
    /// <returns>Progression implementation for the progression order.</returns>
    public static IJpxProgression Create(JpxProgressionOrder progressionOrder, JpxHeader header)
    {
        return progressionOrder switch
        {
            JpxProgressionOrder.LRCP => new JpxLrcpProgression(),
            JpxProgressionOrder.RLCP => new JpxRlcpProgression(),
            JpxProgressionOrder.RPCL => new JpxRpclProgression(header),
            JpxProgressionOrder.PCRL => new JpxPcrlProgression(header),
            JpxProgressionOrder.CPRL => new JpxCprlProgression(header),
            _ => throw new ArgumentException($"Unknown progression order: {progressionOrder.ToString()}")
        };
    }
}
