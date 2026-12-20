using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gives the colors of a shading over the covered pixels of a row.
/// </summary>
internal interface ISnapShadingSampler
{
    /// <summary>
    /// Writes, for each covered pixel of <paramref name="row"/> within <paramref name="columns"/>, indexed from the
    /// row's <see cref="SnapCoverageRow.Start"/>, the shading's color to <paramref name="colors"/> and 1 to
    /// <paramref name="shapes"/> where the shading is defined; every other shape is left as it is.
    /// </summary>
    void SampleRow(in SnapCoverageRow row, in SnapColumnSpan columns, in Span<float> colors, in Span<float> shapes);
}
