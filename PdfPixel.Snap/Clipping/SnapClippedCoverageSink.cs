using PdfPixel.Memory;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap.Clipping;

/// <summary>
/// Passes coverage rows on to <see cref="Sink"/> intersected with a clip, dropping rows left empty.
/// </summary>
internal struct SnapClippedCoverageSink<TSink> : ISnapCoverageSink
    where TSink : ISnapCoverageSink
{
    private readonly SnapClip _clip;
    private readonly PdfMemoryBlock _row;
    private TSink _sink;

    /// <summary>
    /// Initializes a sink passing rows on to <paramref name="sink"/> intersected with <paramref name="clip"/>, merging
    /// each in <paramref name="row"/>, of <see cref="SnapClipRuns.GetRowLength"/> bytes for the width of
    /// <paramref name="clip"/>.
    /// </summary>
    public SnapClippedCoverageSink(SnapClip clip, in PdfMemoryBlock row, TSink sink)
    {
        _clip = clip;
        _row = row;
        _sink = sink;
    }

    /// <summary>
    /// Gets the wrapped sink with the rows it received.
    /// </summary>
    public readonly TSink Sink => _sink;

    /// <inheritdoc />
    public void AddRow(in SnapCoverageRow row)
    {
        SnapCoverageRow clippedRow = SnapClipRuns.Intersect(row, _clip.GetRow(row.Y), _row.Span, _clip.Bounds.Width);

        if (clippedRow.Runs.Length > 0)
        {
            _sink.AddRow(clippedRow);
        }
    }
}
