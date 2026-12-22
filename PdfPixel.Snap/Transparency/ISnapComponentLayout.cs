using System.Numerics;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// How color components, alone or followed by alpha in a premultiplied pixel, load into and store from vectors of four
/// lanes, one chunk of components per vector, so that a compositing formula applied to every component runs once per
/// chunk. A layout holds no state: it is used as <see langword="default"/>, and every member takes the component count.
/// </summary>
internal interface ISnapComponentLayout
{
    /// <summary>
    /// Returns the number of chunks <paramref name="componentCount"/> components fill.
    /// </summary>
    int GetChunkCount(int componentCount);

    /// <summary>
    /// Returns the components of <paramref name="chunk"/> at <paramref name="values"/>, the lanes past the last
    /// component zero.
    /// </summary>
    Vector4 LoadColor(ref float values, int componentCount, int chunk);

    /// <summary>
    /// Writes the lanes of <paramref name="color"/> to the components of <paramref name="chunk"/> at
    /// <paramref name="values"/>.
    /// </summary>
    void StoreColor(ref float values, int componentCount, int chunk, Vector4 color);

    /// <summary>
    /// Returns the components of <paramref name="chunk"/> of the pixel at <paramref name="pixel"/>; the lanes past the
    /// last component are undefined.
    /// </summary>
    Vector4 LoadPixelColor(ref float pixel, int componentCount, int chunk);

    /// <summary>
    /// Writes the lanes of <paramref name="color"/> to the components of <paramref name="chunk"/> of the pixel at
    /// <paramref name="pixel"/>, and <paramref name="alpha"/> after them when it is the last chunk.
    /// </summary>
    void StorePixel(ref float pixel, int componentCount, int chunk, Vector4 color, float alpha);

    /// <summary>
    /// Composites the opaque color at <paramref name="color"/> with Normal over the pixel at <paramref name="pixel"/>:
    /// P′ = (1 − αs)·P + αs·Cs and α′ = (1 − αs)·α + αs.
    /// </summary>
    void ComposeOpaque(ref float pixel, ref float color, int componentCount, float sourceAlpha);

    /// <summary>
    /// Composites the premultiplied pixel at <paramref name="source"/>, scaled by <paramref name="factor"/>, with
    /// Normal over the pixel at <paramref name="pixel"/>: P′ = (1 − αs)·P + f·Ps and α′ = (1 − αs)·α + αs, with
    /// <paramref name="sourceAlpha"/> the scaled source alpha αs.
    /// </summary>
    void ComposePremultiplied(ref float pixel, ref float source, int componentCount, float factor, float sourceAlpha);
}
