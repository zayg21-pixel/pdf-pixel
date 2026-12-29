using PdfPixel.Functions;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The DeviceN color space: color values are tints of several named colorants, one per component.
/// </summary>
public sealed class PdfDeviceNColorSpaceConverter : PdfTintColorSpaceConverter
{
    internal PdfDeviceNColorSpaceConverter(PdfString?[]? names, PdfColorSpaceConverter alternateSpace, PdfFunction tintTransform, PdfDeviceNAttributes? attributes)
        : base(alternateSpace, tintTransform)
    {
        Attributes = attributes;

        PdfString?[] colorantNames = names ?? Array.Empty<PdfString?>();
        var colorants = new PdfNamedColorant[colorantNames.Length];
        bool marksNothing = colorants.Length > 0;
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

            colorants[index] = new PdfNamedColorant(name, this, index, separation, process);
            marksNothing &= colorants[index].Colorant == PdfColorant.None;
        }

        Colorants = colorants;
        MarksNothing = marksNothing;
    }

    /// <summary>
    /// Gets the colorants this space's components are tints of (names), one per component.
    /// </summary>
    public override IReadOnlyList<PdfNamedColorant> Colorants { get; }

    /// <summary>
    /// Gets the additional information about the components (attributes), or <see langword="null"/> when absent.
    /// </summary>
    public PdfDeviceNAttributes? Attributes { get; }
}
