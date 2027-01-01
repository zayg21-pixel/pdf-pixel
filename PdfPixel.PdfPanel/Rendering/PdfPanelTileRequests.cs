using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Scheduling;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Requests of the content tiles of the panel's visible pages: the settings the tiles are produced with and when they
/// are produced.
/// </summary>
public sealed class PdfPanelTileRequests : IDisposable
{
    internal const bool DefaultAntialias = true;
    internal const PdfColorantSeparation DefaultColorantSeparation = PdfColorantSeparation.Automatic;
    internal const bool DefaultApplyTransferFunction = true;
    internal const int DefaultTileSize = 512;
    internal const PdfPanelTileChannelOrder DefaultTileChannelOrder = PdfPanelTileChannelOrder.Rgba;
    internal const long DefaultImageTileCacheCapacity = 32 * 1024 * 1024;
    internal const long DefaultWholeImageCacheCapacity = 32 * 1024 * 1024;

    internal static readonly TimeSpan DefaultScrollContentUpdateDelay = TimeSpan.Zero;
    internal static readonly TimeSpan DefaultZoomContentUpdateDelay = TimeSpan.FromMilliseconds(200);

    private readonly PdfPanelContext _context;
    private readonly PdfPanelScheduler _scheduler;
    private readonly PdfPanelTiles _tiles;
    private readonly Timer _contentUpdateTimer;
    private ContentUpdateRequest? _sentContentRequest;
    private ContentUpdateRequest? _pendingContentRequest;

    internal PdfPanelTileRequests(PdfPanelContext context, PdfPanelScheduler scheduler, PdfPanelTiles tiles)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
        _contentUpdateTimer = new Timer(OnContentUpdateDue, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// If true - antialiasing is enabled for page content.
    /// </summary>
    public bool Antialias { get; set; } = DefaultAntialias;

    /// <summary>
    /// When page content is drawn with overprint and spot colorants, as a press would print it.
    /// </summary>
    public PdfColorantSeparation ColorantSeparation { get; set; } = DefaultColorantSeparation;

    /// <summary>
    /// If true - page content is drawn with the transfer functions it sets.
    /// </summary>
    public bool ApplyTransferFunction { get; set; } = DefaultApplyTransferFunction;

    /// <summary>
    /// Edge length of a single content tile in device pixels.
    /// </summary>
    public int TileSize { get; set; } = DefaultTileSize;

    /// <summary>
    /// Order of the channels of the content tiles' pixels, the order the host shows them in.
    /// </summary>
    public PdfPanelTileChannelOrder TileChannelOrder { get; set; } = DefaultTileChannelOrder;

    /// <summary>
    /// Time a scrolled request waits before the content of the pages that stayed visible is decoded again.
    /// A page that comes into view is decoded at once.
    /// </summary>
    public TimeSpan ScrollContentUpdateDelay { get; set; } = DefaultScrollContentUpdateDelay;

    /// <summary>
    /// Time a zoomed request waits before the content of the pages that stayed visible is decoded again.
    /// A page that comes into view is decoded at once.
    /// </summary>
    public TimeSpan ZoomContentUpdateDelay { get; set; } = DefaultZoomContentUpdateDelay;

    /// <summary>
    /// Bytes of decoded image tiles the document keeps while pages and thumbnails are rasterized.
    /// </summary>
    public long ImageTileCacheCapacity { get; set; } = DefaultImageTileCacheCapacity;

    /// <summary>
    /// Bytes of images decoded whole the document keeps while pages and thumbnails are rasterized.
    /// </summary>
    public long WholeImageCacheCapacity { get; set; } = DefaultWholeImageCacheCapacity;

    /// <summary>
    /// Returns the image cache parameters of <see cref="ImageTileCacheCapacity"/> and
    /// <see cref="WholeImageCacheCapacity"/>.
    /// </summary>
    internal PdfImageCacheParameters CreateImageCacheParameters()
    {
        return new()
        {
            TileCacheCapacity = ImageTileCacheCapacity,
            WholeImageCacheCapacity = WholeImageCacheCapacity
        };
    }

    /// <summary>
    /// Brings the tiles of the pages of the panel's frame to its view and builds a content update request for the tiles
    /// they still need when one of them is not asked for yet or the settings changed. Returns the request when it is to
    /// be sent at once: it is the first, a page appeared or an annotation state changed over a tile still to rasterize;
    /// otherwise returns <see langword="null"/> and sends it after the zoom or the scroll delay.
    /// </summary>
    internal ContentUpdateRequest? Update()
    {
        PdfPanelFrame? frame = _context.Frame;

        if (frame == null)
        {
            return null;
        }

        PdfOptionalContentStates optionalContentStates = _context.Layers.GetStates();
        ContentUpdateRequest? latestRequest = _sentContentRequest;

        if (_pendingContentRequest != null)
        {
            latestRequest = _pendingContentRequest;
        }

        var pageSettings = new PdfPageTileSettings[frame.Pages.Count];

        for (int pageIndex = 0; pageIndex < pageSettings.Length; pageIndex++)
        {
            PdfPanelFramePage framePage = frame.Pages[pageIndex];
            PdfAnnotationStates? annotationStates = framePage.Page.CreateAnnotationStates(
                PdfPanelAnnotationKind.Static,
                frame.Scale,
                frame.ReferenceScale,
                framePage.Rotation);
            pageSettings[pageIndex] = new PdfPageTileSettings(
                Antialias,
                ColorantSeparation,
                ApplyTransferFunction,
                optionalContentStates,
                annotationStates);
        }

        ContentUpdatePage[] requestPages = _tiles.Update(pageSettings);
        bool settingsChanged = latestRequest == null || !HasSettings(latestRequest, frame, optionalContentStates);
        bool annotationsChanged = latestRequest == null;
        bool pagesChanged = latestRequest == null || latestRequest.Pages.Length != requestPages.Length;
        var pageAppeared = false;

        foreach (ContentUpdatePage requestPage in requestPages)
        {
            ContentUpdatePage? previousPage = latestRequest?.Pages.FirstOrDefault(page => page.Page.PageNumber == requestPage.Page.PageNumber);

            if (previousPage == null)
            {
                pagesChanged = true;
                pageAppeared = true;
            }
            else
            {
                if (_tiles.HasUnrequestedTiles(requestPage))
                {
                    pagesChanged = true;
                }

                if (AreAnnotationsChangedOver(previousPage, requestPage, frame))
                {
                    annotationsChanged = true;
                }
            }
        }

        if (!settingsChanged && !pagesChanged && !annotationsChanged)
        {
            return null;
        }

        ContentUpdateRequest request = new(
            frame.Scale,
            frame.ReferenceScale,
            TileSize,
            TileChannelOrder,
            Antialias,
            ColorantSeparation,
            ApplyTransferFunction,
            CreateImageCacheParameters(),
            optionalContentStates,
            requestPages);
        _tiles.SetRequested(requestPages);
        TimeSpan contentUpdateDelay;

        if (latestRequest != null && latestRequest.Scale != frame.Scale)
        {
            contentUpdateDelay = ZoomContentUpdateDelay;
        }
        else
        {
            contentUpdateDelay = ScrollContentUpdateDelay;
        }

        if (_sentContentRequest == null || pageAppeared || annotationsChanged || contentUpdateDelay <= TimeSpan.Zero)
        {
            return request;
        }
        else
        {
            _pendingContentRequest = request;
            _contentUpdateTimer.Change(contentUpdateDelay, Timeout.InfiniteTimeSpan);
            return null;
        }
    }

    /// <summary>
    /// Sends <paramref name="request"/> to the worker, which takes the document locker for it, in place of the one waiting
    /// to be sent.
    /// </summary>
    internal void SendContentRequest(ContentUpdateRequest request)
    {
        _sentContentRequest = request;
        _pendingContentRequest = null;
        _contentUpdateTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _tiles.SetSent(request.Pages);
        _scheduler.UpdateContent(request);
    }

    /// <summary>
    /// Forgets the last request and drops the one waiting to be sent.
    /// </summary>
    internal void Reset()
    {
        _contentUpdateTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _sentContentRequest = null;
        _pendingContentRequest = null;
    }

    /// <summary>
    /// Returns whether a tile of <paramref name="requestPage"/> still to rasterize shows its annotations differently with
    /// its annotation states than with those of <paramref name="previousPage"/>, the same page in the last request built;
    /// when that request had no annotation states for the page, the worker created them once the annotations were loaded.
    /// </summary>
    private bool AreAnnotationsChangedOver(ContentUpdatePage previousPage, ContentUpdatePage requestPage, PdfPanelFrame frame)
    {
        PdfAnnotationStates? previousStates = previousPage.Settings.AnnotationStates;

        if (previousStates == null)
        {
            previousStates = requestPage.Page.CreateAnnotationStates(PdfPanelAnnotationKind.Static, frame.Scale, frame.ReferenceScale, previousPage.Rotation);
        }

        PdfPageTileSettings previousSettings = new(
            requestPage.Settings.Antialias,
            requestPage.Settings.ColorantSeparation,
            requestPage.Settings.ApplyTransferFunction,
            requestPage.Settings.OptionalContentStates,
            previousStates);
        PdfIntegerRectangle pagePixels = PdfPageContentTiler.GetPagePixels(requestPage.Page, frame.Scale);

        foreach (ContentUpdateTile tile in requestPage.Tiles)
        {
            PdfIntegerRectangle tilePixels = PdfPageContentTiler.GetTilePixels(tile.GridPoint, TileSize, pagePixels);
            PdfRectangle destination = PdfPageContentTiler.GetContentRectangle(tilePixels, frame.Scale);

            if (previousSettings.IsOutOfDate(destination, requestPage.Settings, requestPage.Page))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="request"/> was built with the scale of <paramref name="frame"/>, the current
    /// settings and <paramref name="optionalContentStates"/>.
    /// </summary>
    private bool HasSettings(ContentUpdateRequest request, PdfPanelFrame frame, PdfOptionalContentStates optionalContentStates)
    {
        return request.Scale == frame.Scale
            && request.TileSize == TileSize
            && request.TileChannelOrder == TileChannelOrder
            && request.Antialias == Antialias
            && request.ColorantSeparation == ColorantSeparation
            && request.ApplyTransferFunction == ApplyTransferFunction
            && request.ImageCacheParameters.TileCacheCapacity == ImageTileCacheCapacity
            && request.ImageCacheParameters.WholeImageCacheCapacity == WholeImageCacheCapacity
            && request.OptionalContentStates == optionalContentStates;
    }

    private void OnContentUpdateDue(object? state)
    {
        SynchronizationContext? synchronizationContext = _context.Document.SynchronizationContext;

        if (synchronizationContext != null)
        {
            synchronizationContext.Post(OnContentUpdateDueSync, null);
        }
        else
        {
            OnContentUpdateDueSync(null);
        }
    }

    private void OnContentUpdateDueSync(object? state)
    {
        if (_pendingContentRequest == null)
        {
            return;
        }

        SendContentRequest(_pendingContentRequest);
    }

    /// <inheritdoc />
    public void Dispose() => _contentUpdateTimer.Dispose();
}
