using System;
using System.Collections.Generic;

namespace PdfPixel.Color.Transform;

/// <summary>
/// The target components the colorants of a Separation or DeviceN space paint directly (ISO 32000-2 11.7.3).
/// </summary>
public sealed class PdfColorantMapping
{
    /// <summary>
    /// Initializes a mapping of <paramref name="sourceComponentCount"/> source components.
    /// </summary>
    /// <param name="sourceComponentCount">The number of components of the source color space.</param>
    /// <param name="components">The source components painted and the target components they paint.</param>
    public PdfColorantMapping(int sourceComponentCount, IReadOnlyList<PdfColorantComponent> components)
    {
        SourceComponentCount = sourceComponentCount;
        Components = components ?? throw new ArgumentNullException(nameof(components));
    }

    /// <summary>
    /// Gets the number of components of the source color space.
    /// </summary>
    public int SourceComponentCount { get; }

    /// <summary>
    /// Gets the source components painted and the target components they paint; a None colorant paints none.
    /// </summary>
    public IReadOnlyList<PdfColorantComponent> Components { get; }
}
