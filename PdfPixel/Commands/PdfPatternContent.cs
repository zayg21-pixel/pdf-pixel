using PdfPixel.Pattern;
using PdfPixel.Rendering;

namespace PdfPixel.Commands;

/// <summary>
/// The content a pattern paints an object with (ISO 32000-2 8.7): a tiling pattern's repeated cell or a shading
/// pattern's shading. The content composites with the paint of the object.
/// </summary>
public abstract class PdfPatternContent
{
    private protected PdfPatternContent()
    {
    }

    /// <summary>
    /// Returns the content an object painted with <paramref name="pattern"/> in <paramref name="state"/> takes as its
    /// source (ISO 32000-2 8.7, 11.6.7), or <see langword="null"/> when the pattern paints nothing.
    /// </summary>
    /// <param name="pattern">The pattern the object is painted with.</param>
    /// <param name="state">Graphics state the object is painted in.</param>
    internal static PdfPatternContent? FromPattern(PdfPattern pattern, PdfGraphicsState state)
    {
        switch (pattern)
        {
            case PdfTilingPattern tilingPattern:
            {
                return PdfTilingPatternContent.FromPattern(tilingPattern, state);
            }
            case PdfShadingPattern shadingPattern:
            {
                return PdfShadingPatternContent.FromPattern(shadingPattern, state);
            }
            default:
            {
                return null;
            }
        }
    }
}
