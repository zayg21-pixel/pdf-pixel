using PdfPixel.Snap.Rasterization;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Hands each run of a coverage row to a painter: a fully covered run with coverage 1, any other run with its coverage
/// per pixel.
/// </summary>
internal readonly struct SnapRowPainterSink<TPainter> : ISnapCoverageSink
    where TPainter : ISnapRowPainter
{
    private readonly TPainter _painter;

    public SnapRowPainterSink(TPainter painter) => _painter = painter;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void AddRow(in SnapCoverageRow row)
    {
        foreach (SnapCoverageRun run in row.Runs)
        {
            _painter.PaintRow(row.Y, run.Left, run.Count, row.GetCoverage(run));
        }
    }
}
