using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Content;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.Snap;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that records a page's content and annotation commands into the page's cache entry and rasterizes the
/// tiles the request asks for, handing them to the tile callback once each is rasterized or cancelled.
/// </summary>
internal sealed class PdfPageUpdateCacheWorkItem : IWorkItem
{
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPageContentTiler? _tiler;
    private readonly PdfTextExtractor _textExtractor;
    private readonly PdfTextExtractionProperties _textExtractionProperties;
    private readonly PdfContentExtractor _contentExtractor;
    private readonly PdfContentExtractionParameters _contentExtractionParameters;
    private readonly PdfSnapSurfaceParameters _surfaceParameters;
    private readonly ContentUpdateRequest _request;
    private readonly ContentUpdatePage _requestPage;
    private readonly Action<PdfPageRasterizedTiles> _onTilesRasterized;
    private readonly Action<int> _onPageTextExtracted;
    private readonly Action<int> _onAnnotationsLoaded;
    private readonly IPdfCancellableExecutionObserver? _parseObserver;
    private readonly IPdfCancellableExecutionObserver? _contentObserver;

    /// <summary>
    /// Initializes the work item for the given page of a content update request.
    /// Snapshots the current observers from the cache entry so replacements made by
    /// subsequent <see cref="PdfPageCacheEntry.InitializeForRendering"/> calls on the
    /// UI thread cannot affect this already-enqueued item.
    /// </summary>
    public PdfPageUpdateCacheWorkItem(
        ContentUpdatePage requestPage,
        PdfPageContentTiler? tiler,
        PdfTextExtractor textExtractor,
        PdfTextExtractionProperties textExtractionProperties,
        PdfContentExtractor contentExtractor,
        PdfContentExtractionParameters contentExtractionParameters,
        PdfSnapSurfaceParameters surfaceParameters,
        ContentUpdateRequest request,
        Action<PdfPageRasterizedTiles> onTilesRasterized,
        Action<int> onPageTextExtracted,
        Action<int> onAnnotationsLoaded)
    {
        _requestPage = requestPage ?? throw new ArgumentNullException(nameof(requestPage));
        _tiler = tiler;
        _textExtractor = textExtractor;
        _textExtractionProperties = textExtractionProperties;
        _contentExtractor = contentExtractor;
        _contentExtractionParameters = contentExtractionParameters;
        _surfaceParameters = surfaceParameters ?? throw new ArgumentNullException(nameof(surfaceParameters));
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _onTilesRasterized = onTilesRasterized ?? throw new ArgumentNullException(nameof(onTilesRasterized));
        _onPageTextExtracted = onPageTextExtracted ?? throw new ArgumentNullException(nameof(onPageTextExtracted));
        _onAnnotationsLoaded = onAnnotationsLoaded ?? throw new ArgumentNullException(nameof(onAnnotationsLoaded));
        _parseObserver = _requestPage.Page.CacheEntry.ParseObserver;
        _contentObserver = _requestPage.Page.CacheEntry.ContentObserver;
    }

    /// <inheritdoc />
    public bool IsSkippable => !ReferenceEquals(_contentObserver, _requestPage.Page.CacheEntry.ContentObserver) && AreTilesCancelled();

    /// <inheritdoc />
    public async ValueTask ProcessAsync()
    {
        if (_parseObserver == null || _contentObserver == null)
        {
            return;
        }

        await ProcessContentAsync(_parseObserver, _contentObserver).ConfigureAwait(false);
    }

    private bool AreTilesCancelled()
    {
        foreach (ContentUpdateTile tile in _requestPage.Tiles)
        {
            if (!tile.Observer.IsCancelled)
            {
                return false;
            }
        }

        return true;
    }

    private async ValueTask ProcessContentAsync(IPdfCancellableExecutionObserver parseObserver, IPdfCancellableExecutionObserver contentObserver)
    {
        PdfPageTileSettings settings = _requestPage.Settings;
        List<ContentUpdateTile> remainingTiles = [.. _requestPage.Tiles];
        List<PdfPageRasterizedTile> tiles = [];
        bool annotationsLoaded;

        try
        {
            annotationsLoaded = await RecordContentAsync(parseObserver).ConfigureAwait(false);

            settings = _requestPage.ResolveSettings();

            if (_tiler != null)
            {
                await RasterizeTilesAsync(_tiler, settings, remainingTiles, tiles, contentObserver).ConfigureAwait(false);
            }
        }
        finally
        {
            if (remainingTiles.Count > 0)
            {
                PostTiles(settings, remainingTiles, tiles);
            }
        }

        if (annotationsLoaded && _requestPage.Page.CacheEntry.Annotations?.Count > 0)
        {
            _onAnnotationsLoaded(_requestPage.Page.PageNumber);
        }

        bool needsWords = !_requestPage.Page.CacheEntry.Content.Text.HasContent;
        bool needsContentItems = !_requestPage.Page.CacheEntry.Content.ContentItems.HasContent;

        if (needsWords || needsContentItems)
        {
            await contentObserver.YieldAsync().ConfigureAwait(false);

            if (!contentObserver.IsCancelled)
            {
                ExtractContent(extractsWords: needsWords, extractsContentItems: needsContentItems, contentObserver);
            }
        }
    }

    /// <summary>
    /// Records the page's content and annotations and loads its annotations, each only when missing, and returns whether
    /// it loaded the annotations.
    /// </summary>
    private async ValueTask<bool> RecordContentAsync(IPdfCancellableExecutionObserver parseObserver)
    {
        lock (_requestPage.Page.PanelDocument.DocumentLocker)
        {
            if (!_requestPage.Page.CacheEntry.Content.ContentCommandRecording.HasContent)
            {
                PdfCommandRecorder recording = _requestPage.Page.PanelDocument.Document.GeneratePageCommandRecording(_requestPage.Page.PageNumber, RenderingParameters, parseObserver);
                _requestPage.Page.CacheEntry.Content.UpdateContentCommandRecording(recording);
            }
        }

        await parseObserver.YieldAsync().ConfigureAwait(false);

        bool annotationsLoaded;

        lock (_requestPage.Page.PanelDocument.DocumentLocker)
        {
            annotationsLoaded = _requestPage.Page.CacheEntry.LoadAnnotations(_requestPage.Page);

            if (_requestPage.Page.CacheEntry.Annotations?.Count > 0
                && !_requestPage.Page.CacheEntry.AnnotationContent.ContentCommandRecording.HasContent)
            {
                PdfCommandRecorder? annotationRecording = _requestPage.Page.PanelDocument.Document.GetAnnotationRecording(
                    _requestPage.Page.PageNumber,
                    RenderingParameters,
                    parseObserver);
                _requestPage.Page.CacheEntry.AnnotationContent.UpdateContentCommandRecording(annotationRecording);
            }
        }

        return annotationsLoaded;
    }

    /// <summary>
    /// Rasterizes the tiles of the request page that are not cancelled with <paramref name="tiler"/> and
    /// <paramref name="settings"/>, in their order, from the content and annotation recordings of its cache entry, into
    /// <paramref name="tiles"/>, yielding between them as <paramref name="contentObserver"/> says. Once it is cancelled,
    /// hands over the tiles rasterized after each one and removes them from <paramref name="remainingTiles"/> and
    /// <paramref name="tiles"/>.
    /// </summary>
    private async ValueTask RasterizeTilesAsync(
        PdfPageContentTiler tiler,
        PdfPageTileSettings settings,
        List<ContentUpdateTile> remainingTiles,
        List<PdfPageRasterizedTile> tiles,
        IPdfCancellableExecutionObserver contentObserver)
    {
        if (_requestPage.Tiles.Count == 0)
        {
            return;
        }

        PdfPageCacheEntry cacheEntry = _requestPage.Page.CacheEntry;
        PdfCommandRecorder? content;
        PdfCommandRecorder? annotations;

        using (LockedContent<PdfCommandRecorder> lockedContent = cacheEntry.Content.ContentCommandRecording.GetContent())
        {
            content = lockedContent.Content;
        }

        using (LockedContent<PdfCommandRecorder> lockedAnnotations = cacheEntry.AnnotationContent.ContentCommandRecording.GetContent())
        {
            annotations = lockedAnnotations.Content;
        }

        if (content == null)
        {
            return;
        }

        DrawGroupCommand pageGroup = PdfPageContentTiler.CreatePageGroup(_requestPage.Page, content);

        foreach (ContentUpdateTile tile in _requestPage.Tiles)
        {
            PdfPageRaster? raster = tiler.RasterizeTile(_requestPage, _request.Scale, settings, _request.ImageCacheParameters, pageGroup, annotations, tile);

            if (raster != null)
            {
                tiles.Add(new PdfPageRasterizedTile(tile, raster));

                await contentObserver.YieldAsync().ConfigureAwait(false);
            }

            if (contentObserver.IsCancelled && tiles.Count > 0)
            {
                ContentUpdateTile[] rasterizedTiles = [.. tiles.Select(rasterizedTile => rasterizedTile.RequestTile)];
                PostTiles(settings, rasterizedTiles, [.. tiles]);
                remainingTiles.RemoveAll(rasterizedTiles.Contains);
                tiles.Clear();
            }
        }
    }

    private void PostTiles(PdfPageTileSettings settings, IReadOnlyList<ContentUpdateTile> requestTiles, IReadOnlyList<PdfPageRasterizedTile> tiles)
        => _onTilesRasterized(new PdfPageRasterizedTiles(_requestPage.Page.PageNumber, _request.Scale, _request.TileSize, settings, requestTiles, tiles));

    /// <summary>
    /// Follows the page's content recording on a surface without pixels, under the document locker, and stores the words
    /// and content items its content tree collected, each only when asked for.
    /// </summary>
    private void ExtractContent(bool extractsWords, bool extractsContentItems, IPdfCancellableExecutionObserver contentObserver)
    {
        PdfCommandRecorder? recording;

        using (LockedContent<PdfCommandRecorder> lockedRecording = _requestPage.Page.CacheEntry.Content.ContentCommandRecording.GetContent())
        {
            recording = lockedRecording.Content;
        }

        if (recording == null)
        {
            return;
        }

        PdfCommandExecutionContext executionContext = _requestPage.Page.CreateContentExecutionContext(_request.OptionalContentStates, contentObserver);

        lock (_requestPage.Page.PanelDocument.DocumentLocker)
        {
            using PdfSnapSurface surface = new(0, 0, _surfaceParameters, executionContext, _requestPage.Page.PanelDocument.Document.LoggerFactory.CreateLogger<PdfSnapSurface>());
            surface.Process(new ConcatMatrixCommand(_requestPage.Page.PdfToPageMatrix));
            recording.Replay(surface);
        }

        if (extractsWords)
        {
            PdfPageText text = _textExtractor.ExtractText(executionContext.ContentTree.Root, PdfMatrix.Identity, _textExtractionProperties);
            _requestPage.Page.CacheEntry.Content.Text.SetContent(text);
            _onPageTextExtracted(_requestPage.Page.PageNumber);
        }

        if (extractsContentItems)
        {
            PdfContentEntry[] entries = _contentExtractor.ExtractContent(executionContext.ContentTree.Root, _contentExtractionParameters);
            _requestPage.Page.CacheEntry.Content.ContentItems.SetContent(PdfDocumentContentExtensions.CreateContentItems(_requestPage.Page.PageNumber, entries, PdfMatrix.Identity));
        }
    }
}
