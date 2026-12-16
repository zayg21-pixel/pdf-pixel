using PdfPixel.Snap.Rasterization;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// Hands each coverage row that has runs to a painter.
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
        if (!row.Runs.IsEmpty)
        {
            _painter.PaintRow(row);
        }
    }
}
