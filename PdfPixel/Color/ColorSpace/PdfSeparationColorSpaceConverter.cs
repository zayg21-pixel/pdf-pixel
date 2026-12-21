using PdfPixel.Color.Transform;
using PdfPixel.Functions;
using PdfPixel.Objects;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The Separation color space: color values are tints of a single named colorant.
/// </summary>
public sealed class PdfSeparationColorSpaceConverter : PdfColorSpaceConverter
{
    internal PdfSeparationColorSpaceConverter(PdfString? name, PdfColorSpaceConverter? alternateSpace, PdfFunction? tintTransform)
    {
        AlternateSpace = alternateSpace ?? PdfDeviceGrayColorSpaceConverter.Instance;
        TintTransform = tintTransform;
        PdfNamedColorant colorant = new(name, this, AlternateSpace, 0, separation: this, process: null);
        Colorants = new PdfNamedColorant[] { colorant };
        IsNone = colorant.Colorant == PdfColorant.None;
    }

    /// <summary>
    /// Gets whether the space is for the None colorant, so that painting in it marks nothing (ISO 32000-2 8.6.6.4).
    /// </summary>
    public bool IsNone { get; }

    /// <summary>
    /// Gets the alternate color space (alternateSpace), or DeviceGray when absent.
    /// </summary>
    public PdfColorSpaceConverter AlternateSpace { get; }

    /// <summary>
    /// Gets the function mapping a tint to the alternate color space (tintTransform), or <see langword="null"/> when absent.
    /// </summary>
    public PdfFunction? TintTransform { get; }

    /// <inheritdoc />
    public override int Components => 1;

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <summary>
    /// Gets the colorant this space's tints apply to (name), the only one.
    /// </summary>
    public override IReadOnlyList<PdfNamedColorant> Colorants { get; }

    /// <inheritdoc />
    internal override float[] GetInitialComponents() => [1f];

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;
}
