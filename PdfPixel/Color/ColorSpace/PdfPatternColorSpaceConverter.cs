using PdfPixel.Color.Transform;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The Pattern color space: color values are patterns, tiling or shading, instead of components.
/// </summary>
public sealed class PdfPatternColorSpaceConverter : PdfColorSpaceConverter
{
    internal PdfPatternColorSpaceConverter(PdfColorSpaceConverter? underlyingColorSpace) => UnderlyingColorSpace = underlyingColorSpace;

    /// <summary>
    /// Gets the color space an uncolored pattern's tint is given in, or <see langword="null"/> when absent.
    /// </summary>
    public PdfColorSpaceConverter? UnderlyingColorSpace { get; }

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <inheritdoc />
    public override int Components => UnderlyingColorSpace?.Components ?? 0;

    /// <inheritdoc />
    public override IReadOnlyList<PdfNamedColorant> Colorants
    {
        get
        {
            if (UnderlyingColorSpace == null)
            {
                return base.Colorants;
            }
            else
            {
                return UnderlyingColorSpace.Colorants;
            }
        }
    }

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;
}
