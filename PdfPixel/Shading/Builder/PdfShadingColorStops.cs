namespace PdfPixel.Shading.Builder;

/// <summary>
/// Holds the color and position arrays produced by evaluating a shading's
/// functions across its domain range.
/// </summary>
internal sealed class PdfShadingColorStops
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfShadingColorStops"/> class.
    /// </summary>
    /// <param name="colors">Color components of the stops, <paramref name="componentCount"/> per position.</param>
    /// <param name="componentCount">Number of color components of each stop.</param>
    /// <param name="positions">Gradient positions.</param>
    public PdfShadingColorStops(float[] colors, int componentCount, float[] positions)
    {
        Colors = colors;
        ComponentCount = componentCount;
        Positions = positions;
    }

    /// <summary>
    /// Gets the color components of the stops, <see cref="ComponentCount"/> per position.
    /// </summary>
    public float[] Colors { get; }

    /// <summary>
    /// Gets the number of color components of each stop.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets the gradient positions.
    /// </summary>
    public float[] Positions { get; }
}
