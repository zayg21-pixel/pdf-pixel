using System;

namespace PdfPixel.Text.Layout;

/// <summary>
/// The distances from the baseline of a line up to its top and down to its bottom, and the gap below it.
/// </summary>
internal readonly struct PdfTextLineMetrics
{
    public PdfTextLineMetrics(float ascent, float descent, float gap)
    {
        Ascent = ascent;
        Descent = descent;
        Gap = gap;
    }

    public float Ascent { get; }

    public float Descent { get; }

    public float Gap { get; }

    public float Height => Ascent + Descent;

    /// <summary>
    /// Returns the larger of each distance.
    /// </summary>
    public static PdfTextLineMetrics Max(in PdfTextLineMetrics first, in PdfTextLineMetrics second)
        => new(Math.Max(first.Ascent, second.Ascent), Math.Max(first.Descent, second.Descent), Math.Max(first.Gap, second.Gap));
}
