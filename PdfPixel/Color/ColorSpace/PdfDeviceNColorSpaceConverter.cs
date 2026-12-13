using PdfPixel.Color.Transform;
using PdfPixel.Functions;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The DeviceN color space: color values are tints of several named colorants, one per component.
/// </summary>
public sealed class PdfDeviceNColorSpaceConverter : PdfColorSpaceConverter
{
    internal PdfDeviceNColorSpaceConverter(PdfString?[]? names, PdfColorSpaceConverter? alternateSpace, PdfFunction? tintTransform)
    {
        AlternateSpace = alternateSpace ?? PdfDeviceRgbColorSpaceConverter.Instance;
        TintTransform = tintTransform;

        PdfString?[] colorantNames = names ?? Array.Empty<PdfString?>();
        var colorants = new PdfNamedColorant[colorantNames.Length];

        for (int index = 0; index < colorants.Length; index++)
        {
            colorants[index] = new PdfNamedColorant(colorantNames[index], this, index);
        }

        Colorants = colorants;
    }

    /// <summary>
    /// Gets the colorants this space's components are tints of (names), one per component.
    /// </summary>
    public override IReadOnlyList<PdfNamedColorant> Colorants { get; }

    /// <summary>
    /// Gets the alternate color space (alternateSpace), or DeviceRGB when absent.
    /// </summary>
    public PdfColorSpaceConverter AlternateSpace { get; }

    /// <summary>
    /// Gets the function mapping the tints to the alternate color space (tintTransform), or <see langword="null"/> when absent.
    /// </summary>
    public PdfFunction? TintTransform { get; }

    /// <inheritdoc />
    public override int Components => (Colorants.Count > 0) ? Colorants.Count : 1;

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <inheritdoc />
    internal override float[] GetInitialComponents()
    {
        var components = new float[Components];
        for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
        {
            components[componentIndex] = 1f;
        }

        return components;
    }

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;
}
