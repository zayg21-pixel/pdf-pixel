using PdfPixel.Geometry;
using PdfPixel.Rendering;
using PdfPixel.Shading;

namespace PdfPixel.Pattern;

/// <summary>
/// A shading pattern (ISO 32000-2 8.7.4): its shading, placed by the pattern matrix, and the graphics state in effect
/// while it is painted.
/// </summary>
public sealed class PdfShadingPattern : PdfPattern
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfShadingPattern"/> class with the specified parameters.
    /// </summary>
    /// <param name="shading">The shading object referenced by the pattern's /Shading entry.</param>
    /// <param name="matrix">The pattern transformation matrix.</param>
    /// <param name="extGState">Optional graphics state parameters parsed from the pattern's /ExtGState entry (may be null).</param>
    internal PdfShadingPattern(
        PdfShading shading,
        in PdfMatrix matrix,
        PdfGraphicsStateParameters? extGState)
        : base(matrix, PdfPatternType.Shading)
    {
        Shading = shading;
        ExtGState = extGState;
    }

    /// <summary>
    /// Gets the shading object referenced by the pattern's /Shading entry.
    /// </summary>
    public PdfShading Shading { get; }

    /// <summary>
    /// Gets the graphics state parameters put into effect while the pattern is painted, or
    /// <see langword="null"/> when the pattern declares no /ExtGState.
    /// </summary>
    internal PdfGraphicsStateParameters? ExtGState { get; }

    /// <inheritdoc />
    public override string ToString() => $"shading pattern {Shading.ShadingType}";
}
