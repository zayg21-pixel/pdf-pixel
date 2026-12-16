using System.Numerics;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// How a fixed number of color components, alone or followed by alpha in a premultiplied pixel, load into and store
/// from the first lanes of a vector, so that a compositing formula applied to every component runs once per pixel.
/// </summary>
internal interface ISnapComponentLayout
{
    /// <summary>
    /// Gets the number of color components.
    /// </summary>
    int ComponentCount { get; }

    /// <summary>
    /// Returns the components at <paramref name="values"/> in the first lanes, the other lanes zero.
    /// </summary>
    Vector4 LoadColor(ref float values);

    /// <summary>
    /// Writes the first lanes of <paramref name="color"/> to the components at <paramref name="values"/>.
    /// </summary>
    void StoreColor(ref float values, Vector4 color);

    /// <summary>
    /// Returns the components of the pixel at <paramref name="pixel"/> in the first lanes; the other lanes are
    /// undefined.
    /// </summary>
    Vector4 LoadPixelColor(ref float pixel);

    /// <summary>
    /// Writes the first lanes of <paramref name="color"/> and then <paramref name="alpha"/> to the pixel at
    /// <paramref name="pixel"/>.
    /// </summary>
    void StorePixel(ref float pixel, Vector4 color, float alpha);

    /// <summary>
    /// Composites the opaque color at <paramref name="color"/> with Normal over the pixel at <paramref name="pixel"/>:
    /// P′ = (1 − αs)·P + αs·Cs and α′ = (1 − αs)·α + αs.
    /// </summary>
    void ComposeOpaque(ref float pixel, ref float color, float sourceAlpha);

    /// <summary>
    /// Composites the premultiplied pixel at <paramref name="source"/>, scaled by <paramref name="factor"/>, with
    /// Normal over the pixel at <paramref name="pixel"/>: P′ = (1 − αs)·P + f·Ps and α′ = (1 − αs)·α + αs, with
    /// <paramref name="sourceAlpha"/> the scaled source alpha αs.
    /// </summary>
    void ComposePremultiplied(ref float pixel, ref float source, float factor, float sourceAlpha);
}
