using PdfPixel.Color.ColorSpace;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Export;

/// <summary>
/// Options of a PSD file <see cref="PdfImageSamples"/> are written to.
/// </summary>
public sealed class PdfImageSamplesPsdOptions
{
    /// <summary>
    /// Gets a new instance holding the default values.
    /// </summary>
    public static PdfImageSamplesPsdOptions Default => new();

    /// <summary>
    /// Spot colorants written as spot channels, displayed in the color of their full tint: those the samples hold a
    /// channel of. Defaults to none.
    /// </summary>
    public IReadOnlyList<PdfNamedColorant> SpotColorants { get; set; } = [];

    /// <summary>
    /// Resolution of the image in pixels per inch. Defaults to 72.
    /// </summary>
    public float Resolution { get; set; } = 72;
}
