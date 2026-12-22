using PdfPixel.Color.ColorSpace;
using System;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Looks up the vertex colors of a mesh shading in an Indexed color space before interpolation (ISO 32000-2 8.7.4.5.1).
/// </summary>
internal static class SnapMeshPalette
{
    /// <summary>
    /// Writes the color each index of <paramref name="indices"/> selects in <paramref name="palette"/> to
    /// <paramref name="colors"/>, the base color space's components per index.
    /// </summary>
    public static void LookUp(in ReadOnlySpan<float> indices, PdfPalette palette, in Span<float> colors)
    {
        int componentCount = palette.BaseColorSpace.Components;

        for (int vertex = 0; vertex < indices.Length; vertex++)
        {
            palette.GetColor(indices[vertex]).Components.Span.CopyTo(colors.Slice(vertex * componentCount, componentCount));
        }
    }
}
