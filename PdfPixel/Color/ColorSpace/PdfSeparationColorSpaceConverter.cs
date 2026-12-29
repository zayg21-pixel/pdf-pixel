using PdfPixel.Functions;
using PdfPixel.Objects;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The Separation color space: color values are tints of a single named colorant.
/// </summary>
public sealed class PdfSeparationColorSpaceConverter : PdfTintColorSpaceConverter
{
    internal PdfSeparationColorSpaceConverter(PdfString? name, PdfColorSpaceConverter alternateSpace, PdfFunction tintTransform)
        : base(alternateSpace, tintTransform)
    {
        PdfNamedColorant colorant = new(name, this, 0, separation: this, process: null);
        Colorants = new PdfNamedColorant[] { colorant };
        MarksNothing = colorant.Colorant == PdfColorant.None;
        PaintsAllColorants = colorant.Colorant == PdfColorant.All;
    }

    /// <summary>
    /// Gets the colorant this space's tints apply to (name), the only one.
    /// </summary>
    public override IReadOnlyList<PdfNamedColorant> Colorants { get; }
}
