using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Shading;

/// <summary>
/// The geometry of an axial (Type 2) shading (ISO 32000-2 8.7.4.5.3): the axis its color varies along, the function
/// input range t maps to and whether it extends beyond its ends.
/// </summary>
public sealed class PdfAxialGradient : PdfShadingContent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfAxialGradient"/> class.
    /// </summary>
    /// <param name="start">Axis start point, where t is 0.</param>
    /// <param name="end">Axis end point, where t is 1.</param>
    /// <param name="domain">The function input t from 0 to 1 maps to (Domain).</param>
    /// <param name="extendStart">Whether the shading extends beyond its start point.</param>
    /// <param name="extendEnd">Whether the shading extends beyond its end point.</param>
    public PdfAxialGradient(in PdfPoint start, in PdfPoint end, in PdfRange domain, bool extendStart, bool extendEnd)
        : base(bounds: null)
    {
        Start = start;
        End = end;
        Domain = domain;
        ExtendStart = extendStart;
        ExtendEnd = extendEnd;
    }

    /// <summary>
    /// Gets the axis start point, where t is 0.
    /// </summary>
    public PdfPoint Start { get; }

    /// <summary>
    /// Gets the axis end point, where t is 1.
    /// </summary>
    public PdfPoint End { get; }

    /// <summary>
    /// Gets the function input range t from 0 to 1 maps to (Domain).
    /// </summary>
    public PdfRange Domain { get; }

    /// <summary>
    /// Gets whether the shading extends beyond its start point.
    /// </summary>
    public bool ExtendStart { get; }

    /// <summary>
    /// Gets whether the shading extends beyond its end point.
    /// </summary>
    public bool ExtendEnd { get; }
}
