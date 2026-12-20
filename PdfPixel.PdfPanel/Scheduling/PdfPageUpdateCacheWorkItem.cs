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
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that records a page's content and annotation commands into the page's cache entry and rasterizes the
/// tiles the request asks for, handing each one to the tile callback as soon as it is rasterized.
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
    public bool IsSkippable => !ReferenceEquals(_contentObserver, _requestPage.Page.CacheEntry.ContentObserver);

    /// <inheritdoc />
    public async ValueTask ProcessAsync()
    {
        if (_parseObserver == null || _contentObserver == null)
        {
            return;
        }

        await ProcessContentAsync(_parseObserver, _contentObserver).ConfigureAwait(false);
    }

    private async ValueTask ProcessContentAsync(IPdfCancellableExecutionObserver parseObserver, IPdfCancellableExecutionObserver contentObserver)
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
                    contentObserver);
                _requestPage.Page.CacheEntry.AnnotationContent.UpdateContentCommandRecording(annotationRecording);
            }
        }

        if (_tiler != null)
        {
            PdfPageTileSettings settings = _requestPage.Settings;
            IReadOnlyList<PdfPageAnnotation>? pageAnnotations = _requestPage.Page.CacheEntry.Annotations;

            if (settings.AnnotationStates == null && pageAnnotations != null)
            {
                settings = settings.WithAnnotationStates(pageAnnotations.CreateStaticStates(_request.Scale, _request.ReferenceScale, _requestPage.Rotation));
            }

            await RasterizeTilesAsync(_tiler, settings, contentObserver).ConfigureAwait(false);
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

            ExtractContent(extractsWords: needsWords, extractsContentItems: needsContentItems, contentObserver);
        }
    }

    /// <summary>
    /// Rasterizes the tiles at the grid points of the request page with <paramref name="tiler"/> and
    /// <paramref name="settings"/>, in their order, from the content and annotation recordings of its cache entry, until
    /// <paramref name="contentObserver"/> is cancelled, then hands the tiles rasterized to the tiles callback together.
    /// </summary>
    private async ValueTask RasterizeTilesAsync(PdfPageContentTiler tiler, PdfPageTileSettings settings, IPdfCancellableExecutionObserver contentObserver)
    {
        if (_requestPage.GridPoints.Count == 0)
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

        List<PdfPageRasterizedTile> tiles = [];

        try
        {
            DrawGroupCommand pageGroup = PdfPageContentTiler.CreatePageGroup(_requestPage.Page, content);

            foreach (PdfIntegerPoint gridPoint in _requestPage.GridPoints)
            {
                PdfPageRaster? raster = tiler.RasterizeTile(_requestPage, _request.Scale, settings, _request.ImageCacheParameters, pageGroup, annotations, gridPoint, contentObserver);

                if (raster == null)
                {
                    return;
                }

                tiles.Add(new PdfPageRasterizedTile(gridPoint, raster));

                await contentObserver.YieldAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _onTilesRasterized(new PdfPageRasterizedTiles(_requestPage.Page.PageNumber, _request.Scale, _request.TileSize, settings, tiles));
        }
    }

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
            surface.Concat(_requestPage.Page.PdfToPageMatrix);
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
