using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.PdfPanel.Text;
using PdfPixel.Snap;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
using System.Threading;

namespace PdfPixel.PdfPanel;

/// <summary>
/// Document of a panel and the content produced for its pages: decoded pictures, words,
/// content items and thumbnails. Raises the notifications of produced and cleared content on the synchronization context.
/// </summary>
public sealed class PdfPanelDocument : IDisposable
{
    private readonly PdfPanelPage[] _pages;
    private readonly object _disposeLocker = new();
    private bool _disposed;

    private PdfPanelDocument(
        IPdfDocument document,
        object documentLocker,
        IWorkQueue processingQueue,
        IPdfExecutionObserverFactory observerFactory,
        SynchronizationContext? synchronizationContext)
    {
        Document = document ?? throw new ArgumentNullException(nameof(document));
        DocumentLocker = documentLocker ?? throw new ArgumentNullException(nameof(documentLocker));
        SynchronizationContext = synchronizationContext;
        _pages = new PdfPanelPage[document.Pages.Count];

        for (int index = 0; index < _pages.Length; index++)
        {
            _pages[index] = new PdfPanelPage(document.Pages[index], index + 1, this);
        }

        Scheduler = new PdfPanelScheduler(this, processingQueue, observerFactory);
    }

    /// <summary>
    /// Raised when tiles of a page were rasterized together; the handler reads the tiles during the call only.
    /// </summary>
    internal event Action<IReadOnlyList<PdfPageRasterizedTile>>? TilesRasterized;

    /// <summary>
    /// Raised when a page's characters have been extracted, by text extraction or by rendering.
    /// </summary>
    internal event EventHandler<PageTextExtractedEventArgs>? PageTextExtracted;

    /// <summary>
    /// Raised when a page's annotations were loaded, after the first tiles drawn without them.
    /// </summary>
    internal event EventHandler<PdfPanelAnnotationsLoadedEventArgs>? AnnotationsLoaded;

    /// <summary>
    /// Raised when a requested thumbnail was produced; the handler reads the thumbnail during the call only.
    /// </summary>
    internal event Action<PdfPageRenderedThumbnail>? ThumbnailRendered;

    /// <summary>
    /// Raised when extracted content of every page was cleared.
    /// </summary>
    internal event EventHandler<ExtractedContentClearedEventArgs>? ExtractedContentCleared;

    /// <summary>
    /// Document the pages are decoded from. Property reads are thread-safe;
    /// method calls and stream access must lock <see cref="DocumentLocker"/>.
    /// </summary>
    public IPdfDocument Document { get; }

    /// <summary>
    /// Synchronizes access to <see cref="Document"/> and its memory pool; given by the owner of both, and shared by every
    /// document sharing that pool.
    /// </summary>
    public object DocumentLocker { get; }

    /// <summary>
    /// Pages of the document, in page order.
    /// </summary>
    public IReadOnlyList<PdfPanelPage> Pages => _pages;

    /// <summary>
    /// Synchronization context the notifications are posted to, or <see langword="null"/> when they are raised on the calling thread.
    /// </summary>
    internal SynchronizationContext? SynchronizationContext { get; }

    /// <summary>
    /// Scheduler that produces the content of the pages.
    /// </summary>
    internal PdfPanelScheduler Scheduler { get; }

    /// <summary>
    /// What the rasterizers reuse across every draw of the pages.
    /// </summary>
    internal PdfSnapCache SnapCache { get; } = new();

    /// <summary>
    /// Optional content states the words and thumbnails are produced with.
    /// </summary>
    internal PdfOptionalContentStates? OptionalContentStates { get; set; }

    /// <summary>
    /// Returns the page if it exists.
    /// </summary>
    /// <param name="pageNumber">Number of the page.</param>
    /// <param name="page">Viewer page.</param>
    /// <returns>True if page found.</returns>
    public bool TryGetPage(int pageNumber, out PdfPanelPage? page)
    {
        if (pageNumber < 1 || pageNumber > _pages.Length)
        {
            page = null;
            return false;
        }

        page = _pages[pageNumber - 1];
        return true;
    }

    /// <summary>
    /// Gets the annotation popup at the specified page position.
    /// </summary>
    /// <param name="pageNumber">Number of the page.</param>
    /// <param name="pagePosition">Position on the page in PDF coordinates.</param>
    /// <param name="scale">Scale the page is displayed at.</param>
    /// <param name="referenceScale">Scale at which the pages are displayed at a zoom of 100%.</param>
    /// <returns>The annotation popup if found; otherwise, null.</returns>
    public PdfAnnotationPopup? GetAnnotationPopupAt(int pageNumber, in PdfPoint pagePosition, float scale, float referenceScale)
    {
        if (!TryGetPage(pageNumber, out PdfPanelPage? page) || page == null)
        {
            return null;
        }

        return PdfDocumentAnnotationExtractor.GetActiveAnnotation(page, pagePosition, scale, referenceScale);
    }

    /// <summary>
    /// Returns the extracted text of the specified 1-based page number,
    /// or <see langword="null"/> if it has not been extracted yet.
    /// </summary>
    internal PdfPageText? GetPageText(int pageNumber)
    {
        using LockedContent<PdfPageText> lockedText = _pages[pageNumber - 1].CacheEntry.Content.Text.GetContent();

        return lockedText.Content;
    }

    /// <summary>
    /// Returns the extracted content items of the specified 1-based page number in drawing order,
    /// or <see langword="null"/> if they have not been extracted yet.
    /// </summary>
    internal PdfPanelContentItem[]? GetContent(int pageNumber)
    {
        using LockedContent<PdfPanelContentItem[]> lockedContentItems = _pages[pageNumber - 1].CacheEntry.Content.ContentItems.GetContent();

        return lockedContentItems.Content;
    }

    /// <summary>
    /// Raises <see cref="TilesRasterized"/> for <paramref name="tiles"/> on the synchronization context, then releases
    /// their rasters.
    /// </summary>
    internal void NotifyTilesRasterized(IReadOnlyList<PdfPageRasterizedTile> tiles) => Post(() => RaiseTilesRasterized(tiles));

    private void RaiseTilesRasterized(IReadOnlyList<PdfPageRasterizedTile> tiles)
    {
        List<PdfPageRaster> rasters = [];

        try
        {
            TilesRasterized?.Invoke(tiles);
        }
        finally
        {
            foreach (PdfPageRasterizedTile tile in tiles)
            {
                rasters.Add(tile.Raster);
            }

            ReleaseRasters(rasters);
        }
    }

    /// <summary>
    /// Raises <see cref="PageTextExtracted"/> for the specified 1-based page number on the synchronization context.
    /// </summary>
    internal void NotifyPageTextExtracted(int pageNumber) => Post(() => PageTextExtracted?.Invoke(this, new PageTextExtractedEventArgs(pageNumber)));

    /// <summary>
    /// Raises <see cref="AnnotationsLoaded"/> for the specified 1-based page number on the synchronization context.
    /// </summary>
    internal void NotifyAnnotationsLoaded(int pageNumber) => Post(() => AnnotationsLoaded?.Invoke(this, new PdfPanelAnnotationsLoadedEventArgs(pageNumber)));

    /// <summary>
    /// Raises <see cref="ThumbnailRendered"/> for <paramref name="thumbnail"/> on the synchronization context, then
    /// releases its raster.
    /// </summary>
    internal void NotifyThumbnailRendered(PdfPageRenderedThumbnail thumbnail) => Post(() => RaiseThumbnailRendered(thumbnail));

    private void RaiseThumbnailRendered(PdfPageRenderedThumbnail thumbnail)
    {
        try
        {
            ThumbnailRendered?.Invoke(thumbnail);
        }
        finally
        {
            if (thumbnail.Raster != null)
            {
                ReleaseRasters([thumbnail.Raster]);
            }
        }
    }

    /// <summary>
    /// Hands <paramref name="rasters"/>, read by the panel, back to the worker, which returns them to the memory pool;
    /// once the document is disposed, returns them at once under <see cref="DocumentLocker"/>.
    /// </summary>
    private void ReleaseRasters(List<PdfPageRaster> rasters)
    {
        lock (_disposeLocker)
        {
            if (!_disposed)
            {
                Scheduler.ReleaseRasters(rasters);
                return;
            }
        }

        lock (DocumentLocker)
        {
            foreach (PdfPageRaster raster in rasters)
            {
                raster.Dispose();
            }
        }
    }

    /// <summary>
    /// Raises <see cref="ExtractedContentCleared"/> for <paramref name="contentTypes"/> on the synchronization context.
    /// </summary>
    internal void NotifyExtractedContentCleared(CachedContentType contentTypes)
        => Post(() => ExtractedContentCleared?.Invoke(this, new ExtractedContentClearedEventArgs(contentTypes)));

    private void Post(Action raise)
    {
        if (SynchronizationContext == null)
        {
            raise();
            return;
        }

        SynchronizationContext.Post(_ => raise(), null);
    }

    /// <summary>
    /// Generates <see cref="PdfPanelDocument"/> from PDF document.
    /// </summary>
    /// <param name="document">PDF document.</param>
    /// <param name="documentLocker">Synchronizes access to <paramref name="document"/> and its memory pool.</param>
    /// <param name="loggerFactory">Logger factory instance.</param>
    /// <param name="synchronizationContext">
    /// Synchronization context page content notifications are posted to, or <see langword="null"/> to raise them on the decoding thread.
    /// </param>
    /// <returns><see cref="PdfPanelDocument"/>.</returns>
    public static PdfPanelDocument FromDocument(IPdfDocument document, object documentLocker, ILoggerFactory loggerFactory, SynchronizationContext? synchronizationContext)
        => FromDocument(document, documentLocker, new SequentialWorkQueue(loggerFactory.CreateLogger<SequentialWorkQueue>()), new PdfNonYieldingObserverFactory(), synchronizationContext);

    /// <summary>
    /// Generates <see cref="PdfPanelDocument"/> from PDF document.
    /// </summary>
    /// <param name="document">PDF document.</param>
    /// <param name="documentLocker">Synchronizes access to <paramref name="document"/> and its memory pool.</param>
    /// <param name="processingQueue">Queue the page content is decoded on.</param>
    /// <param name="observerFactory">Factory of the execution observers the page content is decoded with.</param>
    /// <param name="synchronizationContext">
    /// Synchronization context page content notifications are posted to, or <see langword="null"/> to raise them on the decoding thread.
    /// </param>
    /// <returns><see cref="PdfPanelDocument"/>.</returns>
    public static PdfPanelDocument FromDocument(
        IPdfDocument document,
        object documentLocker,
        IWorkQueue processingQueue,
        IPdfExecutionObserverFactory observerFactory,
        SynchronizationContext? synchronizationContext)
    {
        return new(document, documentLocker, processingQueue, observerFactory, synchronizationContext);
    }

    /// <summary>
    /// Disposes the underlying scheduler and releases all page resources.
    /// </summary>
    public void Dispose()
    {
        lock (_disposeLocker)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            Scheduler.Dispose();

            foreach (PdfPanelPage page in _pages)
            {
                page.CacheEntry.Dispose();
            }

            SnapCache.Clear();
        }
    }
}
