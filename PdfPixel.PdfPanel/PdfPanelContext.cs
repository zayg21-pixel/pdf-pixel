using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Actions;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Layers;
using PdfPixel.PdfPanel.Layout;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.PdfPanel.Text;
using PdfPixel.PdfPanel.Thumbnails;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace PdfPixel.PdfPanel;

/// <summary>
/// Manages the panel, layout, and rendering state for a PDF panel viewer.
/// </summary>
public sealed class PdfPanelContext : IDisposable
{
    /// <summary>
    /// Default <see cref="ReferenceScale"/>: one inch of the page is 96 device pixels at a zoom of 100%.
    /// </summary>
    public const float DefaultReferenceScale = 96f / 72f;

    internal const float DefaultMinScale = 0.1f;
    internal const float DefaultMaxScale = 10f;
    internal const float DefaultZoomStep = 0.1f;
    private const float ScaleTolerance = 0.001f;

    private readonly PdfPanelScheduler _scheduler;
    private readonly PdfPanelGraphics _graphics = new();
    private readonly Timer _contentUpdateTimer;
    private IPdfPanelLayout _layout = new PdfPanelVerticalLayout();
    private ContentUpdateRequest? _sentContentRequest;
    private ContentUpdateRequest? _pendingContentRequest;

    /// <summary>
    /// Initializes the context with the given document and the factory of the host's targets content tiles are drawn
    /// on.
    /// Page, tile and thumbnail callbacks are posted to the synchronization context <paramref name="document"/> was
    /// created with, or invoked on the calling thread when it was created without one.
    /// </summary>
    public PdfPanelContext(PdfPanelDocument document, IPdfPanelRasterTargetFactory tileTargetFactory)
    {
        Document = document ?? throw new ArgumentNullException(nameof(document));

        if (tileTargetFactory == null)
        {
            throw new ArgumentNullException(nameof(tileTargetFactory));
        }

        _scheduler = document.Scheduler;
        _scheduler.ClearExtractedContent();

        Input = new PdfPanelInput();
        Annotations = new PdfPanelAnnotations(this, document, Input, _graphics);
        Text = new PdfPanelText(Document, Input, _graphics);
        Search = new PdfPanelSearch(this, Text, Document, _graphics);
        Content = new PdfPanelContent(Document, Input, _graphics);
        Layers = new PdfPanelLayers(Document);
        Thumbnails = new PdfPanelThumbnails(Document, _scheduler);
        Actions = new PdfPanelActions(this, Document, Annotations, Layers);
        Renderer = new PdfPanelRenderer();
        Tiles = new PdfPanelTiles(this, _graphics, tileTargetFactory);
        Document.OptionalContentStates = Layers.Configuration?.ToStates();
        _contentUpdateTimer = new Timer(OnContentUpdateDue, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        Document.PageTextExtracted += OnPageTextExtracted;
        Document.ExtractedContentCleared += OnExtractedContentCleared;
    }

    /// <summary>
    /// Width of the panel in device pixels (unscaled panel space).
    /// </summary>
    public float PanelWidth { get; set; }

    /// <summary>
    /// Height of the panel in device pixels (unscaled panel space).
    /// </summary>
    public float PanelHeight { get; set; }

    /// <summary>
    /// Layout that positions the pages within the panel.
    /// </summary>
    public IPdfPanelLayout Layout
    {
        get => _layout;
        set => _layout = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Minimum allowed zoom scale factor.
    /// </summary>
    public float MinScale { get; set; } = DefaultMinScale;

    /// <summary>
    /// Maximum allowed zoom scale factor.
    /// </summary>
    public float MaxScale { get; set; } = DefaultMaxScale;

    /// <summary>
    /// Proportional scale change of a single zoom step (e.g. 0.1 for 10%).
    /// </summary>
    public float ZoomStep { get; set; } = DefaultZoomStep;

    /// <summary>
    /// Total width of all pages including padding, in device pixels after applying <see cref="Scale"/>.
    /// </summary>
    public float ExtentWidth { get; private set; }

    /// <summary>
    /// Total height of all pages including padding, in device pixels after applying <see cref="Scale"/>.
    /// </summary>
    public float ExtentHeight { get; private set; }

    /// <summary>
    /// Vertical scroll offset in device pixels in the scaled panel space.
    /// A value of 0 means the top of the content is aligned with the top of the panel.
    /// </summary>
    public float VerticalOffset { get; set; }

    /// <summary>
    /// Horizontal scroll offset in device pixels in the scaled panel space.
    /// A value of 0 means the left of the content is aligned with the left of the panel.
    /// </summary>
    public float HorizontalOffset { get; set; }

    /// <summary>
    /// Current zoom factor. A value of 1.0 represents the natural size of the pages.
    /// Extent and offset values are expressed in the scaled space.
    /// </summary>
    public float Scale { get; set; } = 1.0f;

    /// <summary>
    /// Scale at which the pages are displayed at a zoom of 100%.
    /// </summary>
    public float ReferenceScale { get; set; } = DefaultReferenceScale;

    /// <summary>
    /// Automatic scaling mode applied to <see cref="Scale"/> by <see cref="Synchronize"/>.
    /// </summary>
    public PdfPanelAutoScaleMode AutoScaleMode { get; set; }

    /// <summary>
    /// Document whose pages are displayed.
    /// </summary>
    public PdfPanelDocument Document { get; }

    /// <summary>
    /// Pointer and key input of the panel.
    /// </summary>
    public PdfPanelInput Input { get; }

    /// <summary>
    /// Text extraction and text selection of the panel.
    /// </summary>
    public PdfPanelText Text { get; }

    /// <summary>
    /// Search of the panel's text.
    /// </summary>
    public PdfPanelSearch Search { get; }

    /// <summary>
    /// Annotation under the pointer and its interaction state.
    /// </summary>
    public PdfPanelAnnotations Annotations { get; }

    /// <summary>
    /// Content item under the pointer and image selection.
    /// </summary>
    public PdfPanelContent Content { get; }

    /// <summary>
    /// Layers (optional content) configuration content is rendered with.
    /// </summary>
    public PdfPanelLayers Layers { get; }

    /// <summary>
    /// Page thumbnails of the panel, cleared when the visibility of a layer changes.
    /// </summary>
    public PdfPanelThumbnails Thumbnails { get; }

    /// <summary>
    /// Actions of the document's open action, of the current page's open and close actions and of activated links,
    /// and navigation to destinations.
    /// </summary>
    public PdfPanelActions Actions { get; }

    /// <summary>
    /// Appearance and rendering quality of the panel.
    /// </summary>
    public PdfPanelRenderer Renderer { get; }

    /// <summary>
    /// Content tiles of the visible pages, which the host shows.
    /// </summary>
    public PdfPanelTiles Tiles { get; }

    /// <summary>
    /// Pages visible at the last <see cref="Render"/>, in render order, with where each is drawn on the panel.
    /// </summary>
    public IReadOnlyList<PdfPanelFramePage> VisiblePages { get; private set; } = [];

    /// <summary>
    /// Gets the panel rectangle in scaled coordinate space.
    /// </summary>
    public PdfRectangle PanelRectangle => PdfRectangle.FromLocationAndSize(HorizontalOffset, VerticalOffset, PanelWidth, PanelHeight);

    /// <summary>
    /// Synchronizes the panel state with the current property values: recalculates dimensions and page positions,
    /// clamps scroll offsets, dispatches pointer input and performs the actions it triggers, together with the
    /// document's open action once the panel has a size and the close and open actions of the pages when the current
    /// page changes. Should be called after changing any property.
    /// </summary>
    public void Synchronize()
    {
        UpdateLayout();

        PdfPanelPointerPosition? pointerPosition = null;

        if (Input.PointerPosition != null)
        {
            pointerPosition = ResolvePointerPosition(Input.PointerPosition.Value);
        }

        Annotations.ClearClicked();
        Input.Synchronize(pointerPosition);

        Actions.Synchronize();

        Text.Synchronize();
        Search.Synchronize();
        Content.Synchronize(Scale);
        Thumbnails.ChannelOrder = Renderer.TileChannelOrder;
        Thumbnails.ImageTileCacheCapacity = Renderer.ImageTileCacheCapacity;
        Thumbnails.WholeImageCacheCapacity = Renderer.WholeImageCacheCapacity;
        _scheduler.SetTextExtractionSettings(Text.ExtractText);
    }

    /// <summary>
    /// Updates <see cref="VisiblePages"/> and the tiles of the visible pages, and starts producing the tiles they still
    /// need.
    /// </summary>
    public void Render()
    {
        RequestPageInfo[] visiblePages = GetVisiblePages().ToArray();

        PdfOptionalContentStates? optionalContentStates = Layers.Configuration?.ToStates();

        if (Document.OptionalContentStates != optionalContentStates)
        {
            Document.OptionalContentStates = optionalContentStates;
            _scheduler.ClearExtractedContent();
            Thumbnails.Clear();
        }

        VisiblePages = CreateFramePages(visiblePages);
        UpdateContent(visiblePages);
        Annotations.UpdateBubbles(visiblePages, Scale, ReferenceScale);
        Tiles.Draw(visiblePages, _graphics.Update());
    }

    /// <summary>
    /// Increases the current scale by <see cref="ZoomStep"/> while preserving the panel offset around the panel center.
    /// </summary>
    public void ZoomIn() => ZoomIn(PanelWidth / 2, PanelHeight / 2);

    /// <summary>
    /// Increases the current scale by <see cref="ZoomStep"/> while preserving the panel offset around the provided center.
    /// </summary>
    /// <param name="centerX">X coordinate in panel space to preserve while zooming.</param>
    /// <param name="centerY">Y coordinate in panel space to preserve while zooming.</param>
    public void ZoomIn(float centerX, float centerY) => Zoom(Scale + (Scale * ZoomStep), centerX, centerY);

    /// <summary>
    /// Decreases the current scale by <see cref="ZoomStep"/> while preserving the panel offset around the panel center.
    /// </summary>
    public void ZoomOut() => ZoomOut(PanelWidth / 2, PanelHeight / 2);

    /// <summary>
    /// Decreases the current scale by <see cref="ZoomStep"/> while preserving the panel offset around the provided center.
    /// </summary>
    /// <param name="centerX">X coordinate in panel space to preserve while zooming.</param>
    /// <param name="centerY">Y coordinate in panel space to preserve while zooming.</param>
    public void ZoomOut(float centerX, float centerY) => Zoom(Scale - (Scale * ZoomStep), centerX, centerY);

    /// <summary>
    /// Sets <see cref="Scale"/> to <paramref name="scale"/> clamped to <see cref="MinScale"/> and <see cref="MaxScale"/>
    /// while preserving the panel offset around the provided center, and turns off <see cref="AutoScaleMode"/>.
    /// </summary>
    /// <param name="scale">The scale to apply.</param>
    /// <param name="centerX">X coordinate in panel space to preserve while zooming.</param>
    /// <param name="centerY">Y coordinate in panel space to preserve while zooming.</param>
    public void Zoom(float scale, float centerX, float centerY)
    {
        AutoScaleMode = PdfPanelAutoScaleMode.NoAutoScale;
        this.UpdateScalePreserveOffset(Clamp(scale, MinScale, MaxScale), centerX, centerY);
    }

    /// <summary>
    /// Resets the visual state and removes every tile.
    /// </summary>
    public void Reset()
    {
        Input.Leave();
        Tiles.Clear();
        VisiblePages = Array.Empty<PdfPanelFramePage>();

        _contentUpdateTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _sentContentRequest = null;
        _pendingContentRequest = null;
    }

    /// <summary>
    /// Maps a panel position to the visible page it falls on.
    /// </summary>
    public PdfPanelPointerPosition ResolvePointerPosition(in PdfPoint panelPosition)
    {
        for (int i = 0; i < Document.Pages.Count; i++)
        {
            PdfPanelPage page = Document.Pages[i];

            if (!page.IsPageVisible(PanelRectangle, Scale))
            {
                continue;
            }

            PdfMatrix matrix = page.PanelToPageMatrix(Scale, HorizontalOffset, VerticalOffset);
            PdfPoint pagePosition = matrix.MapPoint(panelPosition);

            if (page.IsPointInPageBounds(pagePosition))
            {
                return new PdfPanelPointerPosition(panelPosition, new PdfPanelPagePoint(i + 1, pagePosition));
            }
        }

        return new PdfPanelPointerPosition(panelPosition, null);
    }

    /// <summary>
    /// Recalculates dimensions and page positions, scrolls to a recorded navigation target and clamps scroll offsets.
    /// </summary>
    internal void UpdateLayout()
    {
        Scale = Clamp(Scale, MinScale, MaxScale);

        ApplyAutoScale();

        PdfSize extentSize = Layout.CalculateDimensions(Document.Pages, Scale, PanelWidth, PanelHeight);

        ExtentWidth = extentSize.Width;
        ExtentHeight = extentSize.Height;

        Layout.CalculatePageOffsets(Document.Pages, Scale, ExtentWidth, ExtentHeight);

        Actions.ApplyNavigation();

        VerticalOffset = Clamp(VerticalOffset, 0, Math.Max(0, ExtentHeight - PanelHeight));
        HorizontalOffset = Clamp(HorizontalOffset, 0, Math.Max(0, ExtentWidth - PanelWidth));
    }

    private PdfPanelFramePage[] CreateFramePages(RequestPageInfo[] pages)
    {
        var framePages = new PdfPanelFramePage[pages.Length];

        for (int pageIndex = 0; pageIndex < pages.Length; pageIndex++)
        {
            framePages[pageIndex] = new PdfPanelFramePage(pages[pageIndex], Scale);
        }

        return framePages;
    }

    /// <summary>
    /// Brings the tiles of the visible <paramref name="pages"/> to the current view and sends a content update request
    /// for the tiles they still need when one of them is not asked for yet or the settings changed: at once when it is
    /// the first, a page appeared or an annotation state changed over a tile still to rasterize, otherwise after the
    /// zoom or the scroll delay.
    /// </summary>
    private void UpdateContent(RequestPageInfo[] pages)
    {
        ContentUpdateRequest? latestRequest = _sentContentRequest;

        if (_pendingContentRequest != null)
        {
            latestRequest = _pendingContentRequest;
        }

        PdfOptionalContentStates optionalContentStates = GetOptionalContentStates();
        var pageSettings = new PdfPageTileSettings[pages.Length];

        for (int pageIndex = 0; pageIndex < pages.Length; pageIndex++)
        {
            PdfAnnotationStates? annotationStates = PdfPanelAnnotations.CreateStaticStates(pages[pageIndex], Scale, ReferenceScale);
            pageSettings[pageIndex] = new PdfPageTileSettings(
                Renderer.Antialias,
                Renderer.ApplyOverprint,
                Renderer.ApplyTransferFunction,
                optionalContentStates,
                annotationStates);
        }

        ContentUpdatePage[] requestPages = Tiles.Update(pages, pageSettings, Scale, Renderer.TileSize);
        bool settingsChanged = latestRequest == null || !HasSettings(latestRequest, optionalContentStates);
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
                if (Tiles.HasUnrequestedTiles(requestPage))
                {
                    pagesChanged = true;
                }

                if (AreAnnotationsChangedOver(previousPage, requestPage))
                {
                    annotationsChanged = true;
                }
            }
        }

        if (!settingsChanged && !pagesChanged && !annotationsChanged)
        {
            return;
        }

        ContentUpdateRequest request = new(
            Scale,
            ReferenceScale,
            Renderer.TileSize,
            Renderer.TileChannelOrder,
            Renderer.Antialias,
            Renderer.ApplyOverprint,
            Renderer.ApplyTransferFunction,
            Renderer.CreateImageCacheParameters(),
            optionalContentStates,
            requestPages);
        Tiles.SetRequested(requestPages);
        TimeSpan contentUpdateDelay;

        if (latestRequest != null && latestRequest.Scale != Scale)
        {
            contentUpdateDelay = Renderer.ZoomContentUpdateDelay;
        }
        else
        {
            contentUpdateDelay = Renderer.ScrollContentUpdateDelay;
        }

        if (_sentContentRequest == null || pageAppeared || annotationsChanged || contentUpdateDelay <= TimeSpan.Zero)
        {
            SendContentRequest(request);
        }
        else
        {
            _pendingContentRequest = request;
            _contentUpdateTimer.Change(contentUpdateDelay, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>
    /// Returns whether a tile of <paramref name="requestPage"/> still to rasterize shows its annotations differently with
    /// its annotation states than with those of <paramref name="previousPage"/>, the same page in the last request built;
    /// when that request had no annotation states for the page, the worker drew them with none under the pointer.
    /// </summary>
    private bool AreAnnotationsChangedOver(ContentUpdatePage previousPage, ContentUpdatePage requestPage)
    {
        PdfAnnotationStates? previousStates = previousPage.Settings.AnnotationStates;
        IReadOnlyList<PdfPageAnnotation>? pageAnnotations = requestPage.Page.CacheEntry.Annotations;

        if (previousStates == null && pageAnnotations != null)
        {
            previousStates = pageAnnotations.CreateStaticStates(Scale, ReferenceScale, previousPage.Rotation);
        }

        PdfPageTileSettings previousSettings = new(
            requestPage.Settings.Antialias,
            requestPage.Settings.ApplyOverprint,
            requestPage.Settings.ApplyTransferFunction,
            requestPage.Settings.OptionalContentStates,
            previousStates);
        PdfIntegerRectangle pagePixels = PdfPageContentTiler.GetPagePixels(requestPage.Page, Scale);

        foreach (ContentUpdateTile tile in requestPage.Tiles)
        {
            PdfIntegerRectangle tilePixels = PdfPageContentTiler.GetTilePixels(tile.GridPoint, Renderer.TileSize, pagePixels);
            PdfRectangle destination = PdfPageContentTiler.GetContentRectangle(tilePixels, Scale);

            if (previousSettings.IsOutOfDate(destination, requestPage.Settings, requestPage.Page))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="request"/> was built with the current scale, tile size, tile channel order,
    /// antialiasing, overprint, image cache capacities and <paramref name="optionalContentStates"/>.
    /// </summary>
    private bool HasSettings(ContentUpdateRequest request, PdfOptionalContentStates optionalContentStates)
    {
        return request.Scale == Scale
            && request.TileSize == Renderer.TileSize
            && request.TileChannelOrder == Renderer.TileChannelOrder
            && request.Antialias == Renderer.Antialias
            && request.ApplyOverprint == Renderer.ApplyOverprint
            && request.ApplyTransferFunction == Renderer.ApplyTransferFunction
            && request.ImageCacheParameters.TileCacheCapacity == Renderer.ImageTileCacheCapacity
            && request.ImageCacheParameters.WholeImageCacheCapacity == Renderer.WholeImageCacheCapacity
            && request.OptionalContentStates == optionalContentStates;
    }

    private void SendContentRequest(ContentUpdateRequest request)
    {
        _sentContentRequest = request;
        _pendingContentRequest = null;
        _contentUpdateTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        Tiles.SetSent(request.Pages);
        _scheduler.UpdateContent(request);
    }

    /// <summary>
    /// Returns the optional content states of the layers configuration, or of the document's default configuration
    /// when the layers have none.
    /// </summary>
    private PdfOptionalContentStates GetOptionalContentStates()
    {
        PdfUserOptionalContentConfiguration? configuration = Layers.Configuration;

        if (configuration != null)
        {
            return configuration.ToStates();
        }
        else
        {
            return Document.Document.OptionalContentProperties.GetDefaultStates();
        }
    }

    private void OnContentUpdateDue(object? state)
    {
        SynchronizationContext? synchronizationContext = Document.SynchronizationContext;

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

    private IEnumerable<RequestPageInfo> GetVisiblePages()
    {
        for (int i = 0; i < Document.Pages.Count; i++)
        {
            if (Document.Pages[i].IsPageVisible(PanelRectangle, Scale))
            {
                yield return CreateRequestPage(i);
            }
        }
    }

    private RequestPageInfo CreateRequestPage(int index)
    {
        PdfPanelPage page = Document.Pages[index];
        float offsetX = (page.Offset.X - HorizontalOffset) / Scale;
        float offsetY = (page.Offset.Y - VerticalOffset) / Scale;

        return new RequestPageInfo(
            page,
            new PdfPoint(offsetX, offsetY),
            new PdfSize(PanelWidth, PanelHeight),
            Scale,
            Renderer.TileSize);
    }

    private void ApplyAutoScale()
    {
        if (AutoScaleMode == PdfPanelAutoScaleMode.NoAutoScale || Document.Pages.Count == 0)
        {
            return;
        }

        PdfSize fitSize = Layout.CalculateFitSize(Document.Pages);
        float fitScale;

        if (AutoScaleMode == PdfPanelAutoScaleMode.ScaleToWidth)
        {
            float padding = Layout.Padding.Left + Layout.Padding.Right;
            fitScale = (PanelWidth - padding) / fitSize.Width;
        }
        else
        {
            fitScale = (PanelHeight - Layout.PageGap) / fitSize.Height;
        }

        float scale = Clamp(fitScale, MinScale, MaxScale);

        if (Math.Abs(scale - Scale) / Scale <= ScaleTolerance)
        {
            return;
        }

        this.UpdateScalePreserveOffset(scale, 0, 0);
    }

    private void OnPageTextExtracted(object? sender, PageTextExtractedEventArgs args)
    {
        Text.OnPageTextExtracted(args.PageNumber);
        Search.SearchPage(args.PageNumber);
        Tiles.Draw(_graphics.Update());
    }

    private void OnExtractedContentCleared(object? sender, ExtractedContentClearedEventArgs args)
    {
        if ((args.ContentTypes & CachedContentType.Words) != 0)
        {
            Text.OnExtractedContentCleared();
            Search.OnExtractedContentCleared();
            Tiles.Draw(_graphics.Update());
        }
    }

    private static float Clamp(float value, float min, float max)
        => Math.Max(min, Math.Min(max, value));

    /// <inheritdoc />
    public void Dispose()
    {
        Document.PageTextExtracted -= OnPageTextExtracted;
        Document.ExtractedContentCleared -= OnExtractedContentCleared;

        _contentUpdateTimer.Dispose();
        Tiles.Dispose();
        Thumbnails.Dispose();
        Annotations.Dispose();
        Text.Dispose();
        Content.Dispose();
    }
}
