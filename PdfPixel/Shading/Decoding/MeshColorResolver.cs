using PdfPixel.Color.ColorSpace;
using PdfPixel.Objects;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Shading.Decoding;

/// <summary>
/// Resolves the values of a mesh shading's vertices (types 4 to 7): the function input t when the shading has a
/// function, otherwise its color components, through the palette of an Indexed color space.
/// </summary>
internal sealed class MeshColorResolver
{
    private readonly PdfPalette? _palette;

    /// <summary>
    /// Initializes a resolver for the given shading.
    /// </summary>
    /// <param name="shading">Parsed shading model.</param>
    /// <param name="palette">Palette the shading's color values index into, or null when its color space is not Indexed.</param>
    /// <param name="componentCount">Number of color components of every resolved vertex.</param>
    public MeshColorResolver(PdfShading shading, PdfPalette? palette, int componentCount)
    {
        _palette = palette;
        ComponentCount = componentCount;
        IsParametric = shading.Functions.Length > 0;

        if (IsParametric)
        {
            // The parametric value's range comes from the color component pair of the Decode array.
            if (shading.Decode?.Length >= 3)
            {
                ParameterRange = shading.Decode[2];
            }
            else
            {
                ParameterRange = new PdfRange(0f, 1f);
            }
        }
    }

    /// <summary>
    /// True when vertices carry the function input t, false when they carry color components.
    /// </summary>
    public bool IsParametric { get; }

    /// <summary>
    /// Gets the range of the function input t, or <see langword="null"/> when vertices carry color components.
    /// </summary>
    public PdfRange? ParameterRange { get; }

    /// <summary>
    /// Gets the number of color components of every resolved vertex.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets the number of values of every decoded vertex: one parametric value when the shading carries a function,
    /// otherwise <see cref="ComponentCount"/> color components.
    /// </summary>
    public int ValueCount => IsParametric ? 1 : ComponentCount;

    /// <summary>
    /// Writes the <see cref="ValueCount"/> values of a vertex to <paramref name="destination"/> from the components
    /// decoded for it.
    /// </summary>
    /// <param name="components">Decoded components: the parametric value alone when the shading
    /// carries a function, otherwise color components in the shading's color space.</param>
    /// <param name="destination">Receives the vertex values.</param>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public void ResolveVertexValues(in ReadOnlySpan<float> components, in Span<float> destination)
    {
        destination.Clear();

        if (_palette != null && !IsParametric)
        {
            ReadOnlySpan<float> paletteComponents = _palette.GetColor((components.Length > 0) ? components[0] : 0f).Components.Span;
            CopyComponents(paletteComponents, destination);
        }
        else
        {
            CopyComponents(components, destination);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void CopyComponents(in ReadOnlySpan<float> source, in Span<float> destination)
    {
        int count = Math.Min(source.Length, destination.Length);
        source.Slice(0, count).CopyTo(destination);
    }
}
