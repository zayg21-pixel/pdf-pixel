using PdfPixel.PdfPanel.Caching;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that returns the rasters the panel has read to the document's memory pool under the document lock, then
/// trims the pool.
/// </summary>
internal sealed class PdfPageRasterReleaseWorkItem : IWorkItem
{
    private readonly PdfPanelDocument _panelDocument;
    private readonly ConcurrentQueue<PdfPageRaster> _releasedRasters;

    /// <summary>
    /// Initializes the work item that returns every raster in <paramref name="releasedRasters"/> when it runs.
    /// </summary>
    public PdfPageRasterReleaseWorkItem(PdfPanelDocument panelDocument, ConcurrentQueue<PdfPageRaster> releasedRasters)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _releasedRasters = releasedRasters ?? throw new ArgumentNullException(nameof(releasedRasters));
    }

    /// <inheritdoc />
    public bool IsSkippable => false;

    /// <inheritdoc />
    public ValueTask ProcessAsync()
    {
        lock (_panelDocument.DocumentLocker)
        {
            ReturnRasters(_releasedRasters);
            _panelDocument.Document.MemoryPool.Trim();
        }

        return default;
    }

    /// <summary>
    /// Returns every raster in <paramref name="releasedRasters"/> to its memory pool. Called under the document locker.
    /// </summary>
    public static void ReturnRasters(ConcurrentQueue<PdfPageRaster> releasedRasters)
    {
        while (releasedRasters.TryDequeue(out PdfPageRaster? raster))
        {
            raster.Dispose();
        }
    }
}
