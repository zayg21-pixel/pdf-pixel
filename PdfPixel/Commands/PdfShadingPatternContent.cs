using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Shading;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// The content of a shading pattern (ISO 32000-2 8.7.4): its shading, placed by the pattern matrix, over its background
/// within its bounding box.
/// </summary>
public sealed class PdfShadingPatternContent : PdfPatternContent
{
    private PdfShadingPatternContent(PdfShadingSource source, in PdfMatrix matrix, PdfColor? background)
    {
        Source = source;
        Matrix = matrix;
        Background = background;
    }

    /// <summary>
    /// Gets the shading.
    /// </summary>
    public PdfShadingSource Source { get; }

    /// <summary>
    /// Gets the pattern matrix, which maps shading space into the content space of the host painting with the pattern.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Gets the background color (Background), in the color space of the shading's colors, painted within the bounding
    /// box where the shading paints nothing, or <see langword="null"/> when the shading declares none.
    /// </summary>
    public PdfColor? Background { get; }

    /// <summary>
    /// Returns the content of <paramref name="pattern"/> for an object painted in <paramref name="state"/>.
    /// </summary>
    internal static PdfShadingPatternContent FromPattern(PdfShadingPattern pattern, PdfGraphicsState state)
    {
        PdfShading shading = pattern.Shading;
        PdfShadingSource source = shading.GetSource(state.ExecutionObserver);
        PdfColor? background = shading.Background;

        if (background != null && shading.ColorSpace is PdfIndexedColorSpaceConverter indexedColorSpace)
        {
            ReadOnlySpan<float> index = background.Value.Components.Span;
            background = indexedColorSpace.Palette.GetColor((index.Length > 0) ? index[0] : 0f);
        }

        return new PdfShadingPatternContent(source, pattern.Matrix, background);
    }

    /// <inheritdoc />
    public override string ToString() => $"shading pattern {Source.ShadingType}";
}
