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
    internal PdfDeviceNColorSpaceConverter(PdfString?[]? names, PdfColorSpaceConverter? alternateSpace, PdfFunction? tintTransform, PdfDeviceNAttributes? attributes)
    {
        AlternateSpace = alternateSpace ?? PdfDeviceRgbColorSpaceConverter.Instance;
        TintTransform = tintTransform;
        Attributes = attributes;

        PdfString?[] colorantNames = names ?? Array.Empty<PdfString?>();
        var colorants = new PdfNamedColorant[colorantNames.Length];
        bool isAllNone = colorants.Length > 0;
        PdfDeviceNProcess? process = null;

        if (attributes?.Subtype == PdfDeviceNSubtype.NChannel)
        {
            process = attributes.Process;
        }

        for (int index = 0; index < colorants.Length; index++)
        {
            PdfString? name = colorantNames[index];
            PdfSeparationColorSpaceConverter? separation = null;

            if (name != null && attributes?.Colorants != null)
            {
                attributes.Colorants.TryGetValue(name.Value, out separation);
            }

            colorants[index] = new PdfNamedColorant(name, this, AlternateSpace, index, separation, process);
            isAllNone &= colorants[index].Colorant == PdfColorant.None;
        }

        Colorants = colorants;
        IsAllNone = isAllNone;
    }

    /// <summary>
    /// Gets whether every colorant of the space is None, so that painting in it marks nothing (ISO 32000-2 8.6.6.5).
    /// </summary>
    public bool IsAllNone { get; }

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

    /// <summary>
    /// Gets the additional information about the components (attributes), or <see langword="null"/> when absent.
    /// </summary>
    public PdfDeviceNAttributes? Attributes { get; }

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
