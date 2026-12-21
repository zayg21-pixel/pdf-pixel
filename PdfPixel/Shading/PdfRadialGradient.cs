using PdfPixel.Geometry;
using PdfPixel.Objects;

namespace PdfPixel.Shading;

/// <summary>
/// The geometry of a radial (Type 3) shading (ISO 32000-2 8.7.4.5.4): the two circles its color varies between, the
/// function input range t maps to and whether it extends beyond its circles.
/// </summary>
public sealed class PdfRadialGradient : PdfShadingContent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfRadialGradient"/> class.
    /// </summary>
    /// <param name="center0">Center of the start circle, where t is 0.</param>
    /// <param name="radius0">Radius of the start circle.</param>
    /// <param name="center1">Center of the end circle, where t is 1.</param>
    /// <param name="radius1">Radius of the end circle.</param>
    /// <param name="domain">The function input range t from 0 to 1 maps to (Domain).</param>
    /// <param name="extendStart">Whether the shading extends beyond its start circle.</param>
    /// <param name="extendEnd">Whether the shading extends beyond its end circle.</param>
    public PdfRadialGradient(
        in PdfPoint center0,
        float radius0,
        in PdfPoint center1,
        float radius1,
        in PdfRange domain,
        bool extendStart,
        bool extendEnd)
        : base(bounds: null)
    {
        Center0 = center0;
        Radius0 = radius0;
        Center1 = center1;
        Radius1 = radius1;
        Domain = domain;
        ExtendStart = extendStart;
        ExtendEnd = extendEnd;
    }

    /// <summary>
    /// Gets the center of the start circle, where t is 0.
    /// </summary>
    public PdfPoint Center0 { get; }

    /// <summary>
    /// Gets the radius of the start circle.
    /// </summary>
    public float Radius0 { get; }

    /// <summary>
    /// Gets the center of the end circle, where t is 1.
    /// </summary>
    public PdfPoint Center1 { get; }

    /// <summary>
    /// Gets the radius of the end circle.
    /// </summary>
    public float Radius1 { get; }

    /// <summary>
    /// Gets the function input range t from 0 to 1 maps to (Domain).
    /// </summary>
    public PdfRange Domain { get; }

    /// <summary>
    /// Gets whether the shading extends beyond its start circle.
    /// </summary>
    public bool ExtendStart { get; }

    /// <summary>
    /// Gets whether the shading extends beyond its end circle.
    /// </summary>
    public bool ExtendEnd { get; }
}
