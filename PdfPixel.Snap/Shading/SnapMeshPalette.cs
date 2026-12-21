using PdfPixel.Color.ColorSpace;
using System;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Looks up the vertex colors of a mesh shading in an Indexed color space: each vertex's index is replaced by the
/// color it selects in the base color space before any interpolation, which never happens between indices
/// (ISO 32000-2 8.7.4.5.1).
/// </summary>
internal static class SnapMeshPalette
{
    /// <summary>
    /// Writes the color each index of <paramref name="indices"/> selects in <paramref name="palette"/> to
    /// <paramref name="colors"/>, the base color space's components per index.
    /// </summary>
    /// <param name="indices">One index per vertex.</param>
    /// <param name="palette">The palette of the Indexed color space.</param>
    /// <param name="colors">Receives the components of the base color space, per vertex.</param>
    public static void LookUp(in ReadOnlySpan<float> indices, PdfPalette palette, in Span<float> colors)
    {
        int componentCount = palette.BaseColorSpace.Components;

        for (int vertex = 0; vertex < indices.Length; vertex++)
        {
            palette.GetColor(indices[vertex]).Components.Span.CopyTo(colors.Slice(vertex * componentCount, componentCount));
        }
    }
}
