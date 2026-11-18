using PdfPixel.PdfPanel.Rendering;
using System.Diagnostics;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// Hands out the targets of a panel's tiles, which keep no pixels, and logs every change of a page's tiles with the
/// number of targets rented now, of rents so far and of tiles written since the last change.
/// </summary>
internal sealed class PanelTileLog : IPdfPanelRasterTargetFactory
{
    private readonly Stopwatch _clock;
    private int _rentedCount;
    private int _rentCount;
    private int _writeCount;

    /// <summary>
    /// Initializes the log with the clock its timestamps are read from.
    /// </summary>
    public PanelTileLog(Stopwatch clock) => _clock = clock;

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height)
    {
        _rentedCount++;
        _rentCount++;

        return new PanelTileTarget(this, width, height);
    }

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target) => _rentedCount--;

    /// <summary>
    /// Logs the page of <paramref name="args"/> and the counts.
    /// </summary>
    public void OnTilesChanged(object? sender, PdfPanelTilesChangedEventArgs args)
    {
        Console.WriteLine($"{_clock.Elapsed.TotalMilliseconds,10:F1} ms  tiles page {args.PageNumber}: {_writeCount} written, {_rentedCount} rented, {_rentCount} rents");
        _writeCount = 0;
    }

    /// <summary>
    /// Counts a tile written on one of the log's targets.
    /// </summary>
    public void OnTileWritten() => _writeCount++;
}
