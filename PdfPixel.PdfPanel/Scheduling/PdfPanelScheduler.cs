using PdfPixel.Color.ColorSpace;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.Snap;
using PdfPixel.Text;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Produces page content, words and thumbnails for the requests of a panel and stores them in its <see cref="PdfPanelDocument"/>.
/// </summary>
internal sealed partial class PdfPanelScheduler : IDisposable
{
    private static readonly TimeSpan IdleTrimDelay = TimeSpan.FromSeconds(1);

    private readonly PdfPanelDocument _panelDocument;
    private readonly IWorkQueue _processingQueue;
    private readonly IPdfExecutionObserverFactory _observerFactory;
    private readonly PdfTextExtractor _textExtractor = new();
    private readonly PdfTextExtractionProperties _textExtractionProperties = new();
    private readonly PdfSnapSurfaceParameters _surfaceParameters;
    private readonly ConcurrentQueue<PdfPageRaster> _releasedRasters = [];
    private PdfPageContentTiler? _tiler;
    private CancellationTokenSource? _idleTrimCancellation;
    private long _wholeImageCacheCapacity = PdfPanelRenderer.DefaultWholeImageCacheCapacity;

    /// <summary>
    /// Initializes the scheduler for <paramref name="panelDocument"/>.
    /// </summary>
    public PdfPanelScheduler(PdfPanelDocument panelDocument, IWorkQueue processingQueue, IPdfExecutionObserverFactory observerFactory)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _observerFactory = observerFactory ?? throw new ArgumentNullException(nameof(observerFactory));
        _processingQueue = processingQueue;
        _surfaceParameters = new PdfSnapSurfaceParameters(PdfDeviceRgbColorSpaceConverter.Instance, panelDocument.Document.MemoryPool, panelDocument.SnapCache);
    }

    /// <summary>
    /// Gets the parameters of every Snap surface of the document, used under the document locker.
    /// </summary>
    public PdfSnapSurfaceParameters SurfaceParameters => _surfaceParameters;

    /// <summary>
    /// Clears the extracted content of every page; <see cref="PdfPanelDocument.ExtractedContentCleared"/> is raised when done.
    /// </summary>
    public void ClearExtractedContent() => EnqueueClear(CachedContentType.Words);

    private void EnqueueClear(CachedContentType contentTypes)
        => Enqueue(new PdfPageClearCacheWorkItem(_panelDocument, _panelDocument.Pages, contentTypes, _wholeImageCacheCapacity, OnExtractedContentCleared));

    private void OnExtractedContentCleared(CachedContentType contentTypes)
    {
        _panelDocument.NotifyExtractedContentCleared(contentTypes);
        EnqueueNextTextExtraction();
    }

    /// <summary>
    /// Requests returning <paramref name="rasters"/>, read by the panel, to the document's memory pool on the worker.
    /// </summary>
    public void ReleaseRasters(IEnumerable<PdfPageRaster> rasters)
    {
        foreach (PdfPageRaster raster in rasters)
        {
            _releasedRasters.Enqueue(raster);
        }

        Enqueue(new PdfPageRasterReleaseWorkItem(_panelDocument, _releasedRasters));
    }

    /// <summary>
    /// Queues <paramref name="item"/>, then a trim of the document's memory pool after <see cref="IdleTrimDelay"/>,
    /// cancelling the trim queued before.
    /// </summary>
    private void Enqueue(IWorkItem item)
    {
        _processingQueue.Enqueue(item);

        CancellationTokenSource idleTrimCancellation = new();
        CancellationToken idleTrimToken = idleTrimCancellation.Token;
        CancelIdleTrim(Interlocked.Exchange(ref _idleTrimCancellation, idleTrimCancellation));
        _processingQueue.Enqueue(new PdfMemoryPoolTrimWorkItem(_panelDocument, in IdleTrimDelay, in idleTrimToken));
    }

    private static void CancelIdleTrim(CancellationTokenSource? idleTrimCancellation)
    {
        if (idleTrimCancellation == null)
        {
            return;
        }

        idleTrimCancellation.Cancel();
        idleTrimCancellation.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        SetTextExtractionSettings(false);
        CancelThumbnails();
        CancelIdleTrim(Interlocked.Exchange(ref _idleTrimCancellation, null));
        _processingQueue.Dispose();

        lock (_panelDocument.DocumentLocker)
        {
            PdfPageRasterReleaseWorkItem.ReturnRasters(_releasedRasters);
            _tiler?.Dispose();
            _thumbnailRasterizer?.Dispose();
        }
    }
}
