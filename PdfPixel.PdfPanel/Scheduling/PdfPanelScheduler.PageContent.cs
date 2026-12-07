using PdfPixel.Commands;
using PdfPixel.Content;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Scheduling;

internal sealed partial class PdfPanelScheduler
{
    private static readonly PdfContentKind[] ExtractedContentKinds = [PdfContentKind.Path, PdfContentKind.Image, PdfContentKind.Shading, PdfContentKind.Form];

    private readonly HashSet<int> _requestedPageNumbers = [];
    private readonly HashSet<int> _contentCachePageNumbers = [];
    private readonly PdfContentExtractor _contentExtractor = new();
    private readonly PdfContentExtractionParameters _contentExtractionParameters = new() { ContentKinds = ExtractedContentKinds };

    /// <summary>
    /// Cancels and evicts the content of the pages <paramref name="request"/> no longer holds, then starts decoding its
    /// pages in their order and rasterizing the tiles it asks for, and queues the pending thumbnails after them.
    /// </summary>
    public void UpdateContent(ContentUpdateRequest request)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (_tiler == null
            || _tiler.TileSize != request.TileSize
            || _tiler.ChannelOrder != request.TileChannelOrder)
        {
            lock (_panelDocument.DocumentLocker)
            {
                _tiler?.Dispose();
                _tiler = new PdfPageContentTiler(_panelDocument, request.TileSize, request.TileChannelOrder, _surfaceParameters);
            }
        }

        HashSet<int> requestedPageNumbers = new(request.Pages.Select(page => page.Page.PageNumber));

        CancelThumbnails();
        CancelTextExtraction();

        CancelPages(_requestedPageNumbers.Except(requestedPageNumbers));
        _requestedPageNumbers.Clear();
        _requestedPageNumbers.UnionWith(requestedPageNumbers);

        if (request.Pages.Length > 0)
        {
            lock (_textExtractionLocker)
            {
                _textExtractionStartPageNumber = request.Pages[0].Page.PageNumber;
            }
        }

        _wholeImageCacheCapacity = request.WholeImageCacheCapacity;
        EvictContentCache();

        foreach (ContentUpdatePage page in request.Pages)
        {
            EnqueueContentUpdate(page, request);
        }

        RequeueThumbnailRequests();
        EnqueueNextTextExtraction();
    }

    private void EnqueueContentUpdate(ContentUpdatePage requestPage, ContentUpdateRequest request)
    {
        PdfPanelPage page = requestPage.Page;

        _contentCachePageNumbers.Add(page.PageNumber);
        page.CacheEntry.InitializeForRendering(_observerFactory, page.PageNumber);
        _processingQueue.Enqueue(new PdfPageUpdateCacheWorkItem(
            requestPage,
            _tiler,
            _textExtractor,
            _textExtractionProperties,
            _contentExtractor,
            _contentExtractionParameters,
            _surfaceParameters,
            request,
            _panelDocument.NotifyTilesRasterized,
            _panelDocument.NotifyPageTextExtracted,
            _panelDocument.NotifyAnnotationsLoaded));
    }

    private void CancelPages(IEnumerable<int> pageNumbers)
    {
        foreach (int pageNumber in pageNumbers.ToList())
        {
            _panelDocument.Pages[pageNumber - 1].CacheEntry.Cancel();
        }
    }

    /// <summary>
    /// Clears the decoded content of the pages that are not in the last request, then trims the images decoded whole.
    /// </summary>
    private void EvictContentCache()
    {
        List<PdfPanelPage> evictedPages = [];

        foreach (int pageNumber in _contentCachePageNumbers)
        {
            if (_requestedPageNumbers.Contains(pageNumber))
            {
                continue;
            }

            PdfPanelPage evictedPage = _panelDocument.Pages[pageNumber - 1];
            evictedPage.CacheEntry.Cancel();
            evictedPages.Add(evictedPage);
        }

        foreach (PdfPanelPage evictedPage in evictedPages)
        {
            _contentCachePageNumbers.Remove(evictedPage.PageNumber);
        }

        if (evictedPages.Count > 0)
        {
            _processingQueue.Enqueue(new PdfPageClearCacheWorkItem(
                _panelDocument,
                evictedPages,
                CachedContentType.Content | CachedContentType.WholeImages,
                _wholeImageCacheCapacity,
                null));
        }
    }
}
