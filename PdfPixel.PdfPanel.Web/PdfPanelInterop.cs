using Microsoft.Extensions.Logging;
using PdfPixel.Encryption;
using PdfPixel.Files;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Memory;
using PdfPixel.Navigation;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.PdfPanel.Text;
using PdfPixel.PdfPanel.Thumbnails;
using PdfPixel.PdfPanel.Web.Dto;
using PdfPixel.PdfPanel.Web.Dto.Converters;
using PdfPixel.PdfPanel.Web.Emscripten;
using PdfPixel.PdfPanel.Web.Rendering;
using PdfPixel.Fonts.Substitution;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Threading;

namespace PdfPixel.PdfPanel.Web;

[SupportedOSPlatform("browser")]
internal static partial class PdfPanelInterop
{
    private static readonly Dictionary<string, PdfPanelResources> ResourcesMap = [];

    private static readonly ILoggerFactory LoggerFactory = new EmscriptenConsoleLoggerFactory(LogLevel.Warning);

    private static readonly ILogger Logger = LoggerFactory.CreateLogger(typeof(PdfPanelInterop));

    private static readonly PdfMemoryPool MemoryPool = new();

    private static readonly object DocumentLocker = new();

    // TODO: The browser has no system fonts, so the fallback family cannot load; fonts to substitute are still to be supplied.
    private static readonly PdfDocumentReader DocumentReader = new(LoggerFactory, new PdfFontSubstitutor([], "Helvetica", LoggerFactory), MemoryPool);

    private static bool _isInitialized;

    [JSExport]
    internal static void Initialize()
    {
        if (_isInitialized)
        {
            return;
        }

        Logger.LogInformation("PdfPanelInterop initialized");

        _isInitialized = true;
    }

    [JSExport]
    public static void RegisterPanel(string containerId, JSObject configuration)
    {
        if (!_isInitialized)
        {
            return;
        }

        if (ResourcesMap.ContainsKey(containerId))
        {
            return;
        }

        try
        {
            PdfPanelResources resources = new(containerId);

            resources.YieldInterval = TimeSpan.FromMilliseconds(configuration.GetPropertyAsDouble("yieldInterval"));
            ReadConfiguration(configuration, resources.Configuration);

            ResourcesMap[containerId] = resources;
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error registering container with id '{ContainerId}'", containerId);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Updates the panel values set in <paramref name="configuration"/>,
    /// and applies them to the context of the loaded document.
    /// </summary>
    [JSExport]
    public static void UpdateConfiguration(string containerId, JSObject configuration)
    {
        if (!_isInitialized)
        {
            return;
        }

        if (!ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources))
        {
            return;
        }

        try
        {
            ReadConfiguration(configuration, resources.Configuration);

            if (resources.Context != null)
            {
                resources.Configuration.ApplyConfiguration(resources.Context);
            }
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error updating configuration of container '{Id}'", containerId);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Returns the selected content of the given container: <c>{ type: 'image', png }</c> for a selected image,
    /// <c>{ type: 'text', text }</c> for selected text, or null when nothing is selected or the selected image cannot be
    /// decoded.
    /// </summary>
    [JSExport]
    public static JSObject? GetSelectedContent(string containerId)
    {
        if (!ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources) || resources.Context == null)
        {
            return null;
        }

        PdfPanelImageContentItem? selectedImage = resources.Context.Content.SelectedImage;

        if (selectedImage != null)
        {
            PdfCancellationExecutionObserver observer = new(CancellationToken.None);
            byte[]? png;

            lock (resources.Context.Document.DocumentLocker)
            {
                png = selectedImage.Image.DecodePng(PdfImageDecodingParameters.Default, observer);
            }

            return (png == null) ? null : CreateSelectedImage(png);
        }

        string text = resources.Context.Text.SelectedText;

        if (text.Length == 0)
        {
            return null;
        }

        return CreateSelectedText(text);
    }

    [JSExport]
    public static void UnregisterPanel(string containerId)
    {
        if (!_isInitialized)
        {
            return;
        }

        if (ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources))
        {
            DisposeContext(resources);
            resources.Document?.Dispose();
            resources.Document?.Document.Dispose();

            ResourcesMap.Remove(containerId);
        }
    }

    /// <summary>
    /// Loads <paramref name="document"/> into the panel of <paramref name="containerId"/>, opening an encrypted document
    /// with the JS <paramref name="credential"/>, and returns the JSON result; the shown document is kept when
    /// loading fails.
    /// </summary>
    [JSExport]
    internal static string SetDocument(string containerId, byte[] document, JSObject? credential)
    {
        if (!_isInitialized)
        {
            return DocumentDtoConverter.CreateDocumentError("error", "The runtime is not initialized.");
        }

        if (!ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources))
        {
            Logger.LogWarning("Received document data for unknown container id '{Id}'", containerId);
            return DocumentDtoConverter.CreateDocumentError("error", $"No panel is registered with id '{containerId}'.");
        }

        if (document == null || document.Length == 0)
        {
            return DocumentDtoConverter.CreateDocumentError("empty", "The document data is empty.");
        }

        IPdfDocument loadedDocument;
        resources.Credential = ReadCredential(credential);
        resources.LastCredentialRequest = null;

        try
        {
            Logger.LogInformation("Reading PDF document, size={Size} bytes", document.Length);
            loadedDocument = DocumentReader.Read(new MemoryStream(document), resources.OnCredentialRequested);
        }
        catch (PdfAuthenticationException ex)
        {
            Logger.LogInformation("PDF document for container '{Id}' is not opened: {Message}", containerId, ex.Message);
            return DocumentDtoConverter.CreateCredentialRequestedResult("encrypted", ex.Message, resources.LastCredentialRequest);
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error loading PDF document for container '{Id}'", containerId);
            return DocumentDtoConverter.CreateDocumentError(GetDocumentErrorReason(ex), ex.Message);
        }
#pragma warning restore CA1031
        finally
        {
            resources.Credential = null;
        }

        try
        {
            resources.Document?.Dispose();
            resources.Document?.Document.Dispose();

            resources.Document = PdfPanelDocument.FromDocument(
                loadedDocument,
                DocumentLocker,
                new SequentialWorkQueue(LoggerFactory.CreateLogger<SequentialWorkQueue>()),
                new PdfYieldingObserverFactory(resources.YieldInterval),
                SynchronizationContext.Current);

            Logger.LogInformation("PDF document parsed, pages={PageCount}", resources.Document.Pages.Count);

            DisposeContext(resources);
            resources.Context = new PdfPanelContext(resources.Document, resources.TileResourceFactory, resources.ThumbnailResourceFactory);
            resources.Configuration.ApplyConfiguration(resources.Context);
            resources.Context.Actions.ActionRequested += resources.OnActionRequested;
            resources.Context.Search.MatchesChanged += resources.OnSearchMatchesChanged;
            resources.Context.Text.TextExtracted += resources.OnTextExtracted;
            resources.Context.Tiles.TilesChanged += resources.OnTilesChanged;
            resources.Context.Thumbnails.ThumbnailReady += resources.OnThumbnailReady;
            resources.Context.Thumbnails.Cleared += resources.OnThumbnailsCleared;
            resources.SearchResultsChanged = true;
            resources.CurrentSearchRange = null;

            CreateViewModels(resources, resources.Document, resources.Context);

            return DocumentDtoConverter.CreateDocumentResult(resources);
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error showing PDF document for container '{Id}'", containerId);
            return DocumentDtoConverter.CreateDocumentError("error", ex.Message);
        }
#pragma warning restore CA1031
    }

    /// <summary>
    /// Scrolls the panel of <paramref name="containerId"/> to a page and view given by the JS destination object
    /// on the next redraw.
    /// </summary>
    [JSExport]
    public static bool ScrollToDestination(string containerId, JSObject destination)
    {
        if (!TryGetContext(containerId, out PdfPanelContext? context))
        {
            return false;
        }

        PdfPageNumberDestination? pageDestination = ReadDestination(destination);

        if (pageDestination == null)
        {
            Logger.LogWarning("Unknown destination fit type '{FitType}'", destination.GetPropertyAsString("fitType"));
            return false;
        }

        context.Actions.ScrollToDestination(pageDestination);
        return true;
    }

    /// <summary>
    /// Rotates one page of the panel of <paramref name="containerId"/> by <paramref name="degrees"/>, keeping the current page in view.
    /// </summary>
    [JSExport]
    public static bool RotatePage(string containerId, int pageNumber, int degrees)
    {
        if (degrees % 90 != 0 || !TryGetContext(containerId, out PdfPanelContext? context))
        {
            return false;
        }

        if (!context.Document.TryGetPage(pageNumber, out PdfPanelPage? page) || page == null)
        {
            return false;
        }

        int currentPage = context.GetCurrentPage();
        page.Rotation += degrees;
        context.Actions.ScrollToPage(currentPage);
        return true;
    }

    /// <summary>
    /// Rotates every page of the panel of <paramref name="containerId"/> by <paramref name="degrees"/>, keeping the current page in view.
    /// </summary>
    [JSExport]
    public static bool RotatePages(string containerId, int degrees)
    {
        if (degrees % 90 != 0 || !TryGetContext(containerId, out PdfPanelContext? context))
        {
            return false;
        }

        int currentPage = context.GetCurrentPage();

        foreach (PdfPanelPage page in context.Document.Pages)
        {
            page.Rotation += degrees;
        }

        context.Actions.ScrollToPage(currentPage);
        return true;
    }

    /// <summary>
    /// Performs the action of the outline item with <paramref name="handle"/>, or navigates to its destination
    /// when it has no action, on the next redraw.
    /// </summary>
    [JSExport]
    public static bool ActivateOutlineItem(string containerId, int handle)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources) || resources.Outlines == null)
        {
            return false;
        }

        if (handle < 0 || handle >= resources.OutlineItems.Count)
        {
            return false;
        }

        resources.Outlines.Activate(resources.OutlineItems[handle]);
        return true;
    }

    /// <summary>
    /// Renders content with the layer configuration of <paramref name="handle"/>.
    /// </summary>
    [JSExport]
    public static bool SetLayerConfiguration(string containerId, int handle)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources) || resources.Layers == null)
        {
            return false;
        }

        if (handle < 0 || handle >= resources.Layers.Configurations.Count)
        {
            return false;
        }

        resources.Layers.Configuration = resources.Layers.Configurations[handle];
        return true;
    }

    /// <summary>
    /// Shows or hides the layer of <paramref name="handle"/>; showing it hides the other layers of its radio-button sets.
    /// </summary>
    [JSExport]
    public static bool SetLayerVisible(string containerId, int handle, bool visible)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources))
        {
            return false;
        }

        if (handle < 0 || handle >= resources.LayerItems.Count || !resources.LayerItems[handle].IsLayer)
        {
            return false;
        }

        resources.LayerItems[handle].IsVisible = visible;
        return true;
    }

    /// <summary>
    /// Returns the JS result of reading the embedded file of <paramref name="handle"/>, decrypting it with the JS
    /// <paramref name="credential"/> when it requires one, or null when there is no such file.
    /// </summary>
    [JSExport]
    public static JSObject? GetFileBytes(string containerId, int handle, JSObject? credential)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources) || resources.Document == null)
        {
            return null;
        }

        if (handle < 0 || handle >= resources.Files.Count)
        {
            return null;
        }

        PdfFileSpecification fileSpecification = resources.Files[handle];
        PdfEmbeddedFile? embeddedFile = fileSpecification.UnicodeEmbeddedFile ?? fileSpecification.EmbeddedFile;

        if (embeddedFile == null)
        {
            return null;
        }

        resources.Credential = ReadCredential(credential);
        resources.LastCredentialRequest = null;

        try
        {
            lock (resources.Document.DocumentLocker)
            {
                using PdfMemoryBlock data = embeddedFile.Stream.DecodeAsMemory((int)PdfMemoryCategory.EmbeddedFiles);

                return CreateFileResult(data.Memory.ToArray());
            }
        }
        catch (PdfAuthenticationException ex)
        {
            Logger.LogInformation("Embedded file of container '{Id}' is not opened: {Message}", containerId, ex.Message);
            return CreateCredentialRequestedResult("encrypted", ex.Message, resources.LastCredentialRequest);
        }
        finally
        {
            resources.Credential = null;
        }
    }

    /// <summary>
    /// Returns the JSON thumbnail layout <c>[{ pageNumber, width, height, rotation }]</c> of the pages of the panel of
    /// <paramref name="containerId"/>, or <see langword="null"/> when the panel has no document.
    /// </summary>
    [JSExport]
    public static string? GetThumbnailLayout(string containerId)
    {
        if (!TryGetContext(containerId, out PdfPanelContext? context))
        {
            return null;
        }

        return ThumbnailDtoConverter.CreateLayout(context);
    }

    /// <summary>
    /// Returns the id of the canvas of the thumbnail of a page in the canvas store, or <see langword="null"/> when it
    /// has not been produced.
    /// </summary>
    [JSExport]
    public static int? GetThumbnail(string containerId, int pageNumber)
    {
        if (!TryGetContext(containerId, out PdfPanelContext? context) || pageNumber < 1 || pageNumber > context.Document.Pages.Count)
        {
            return null;
        }

        return (context.Thumbnails.Get(pageNumber) as WebThumbnailResource)?.Id;
    }

    /// <summary>
    /// Sets whether the thumbnail of a page is shown by the view. While it is visible, the thumbnail is requested and
    /// its canvas is passed to the thumbnail subscriber of the panel when it is produced, at once when it already is,
    /// and again whenever it is produced anew. A thumbnail that is no longer visible may be evicted.
    /// </summary>
    [JSExport]
    public static bool SetThumbnailVisible(string containerId, int pageNumber, bool isVisible)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources) || resources.Thumbnails == null)
        {
            return false;
        }

        IReadOnlyList<PdfThumbnailViewModel> thumbnails = resources.Thumbnails.Items;

        if (pageNumber < 1 || pageNumber > thumbnails.Count)
        {
            return false;
        }

        thumbnails[pageNumber - 1].IsVisible = isVisible;
        ReportThumbnail(resources, pageNumber);
        return true;
    }

    /// <summary>
    /// Passes the canvas id of the thumbnail of a page to the thumbnail subscriber of the panel of
    /// <paramref name="resources"/> when its item is visible and the thumbnail is produced.
    /// </summary>
    internal static void ReportThumbnail(PdfPanelResources resources, int pageNumber)
    {
        if (resources.Context == null || resources.Thumbnails == null || !resources.Thumbnails.Items[pageNumber - 1].IsVisible)
        {
            return;
        }

        if (resources.Context.Thumbnails.Get(pageNumber) is WebThumbnailResource thumbnail)
        {
            ThumbnailUpdated(resources.ContainerId, pageNumber, thumbnail.Id);
        }
    }

    /// <summary>
    /// Requests the thumbnails of the visible thumbnail items of <paramref name="resources"/> and, while placeholders are
    /// drawn, of its visible pages, and cancels the rest.
    /// </summary>
    internal static void UpdateThumbnailRequests(PdfPanelResources resources)
    {
        if (resources.Context == null)
        {
            return;
        }

        HashSet<int> wantedPageNumbers = [];

        if (resources.Thumbnails != null)
        {
            wantedPageNumbers.UnionWith(resources.Thumbnails.Items.Where(item => item.IsVisible).Select(item => item.PageNumber));
        }

        if (resources.Configuration.ThumbnailPlaceholderMode != PdfPanelThumbnailPlaceholderMode.None)
        {
            foreach (PdfPanelFramePage page in resources.Context.VisiblePages)
            {
                wantedPageNumbers.Add(page.PageNumber);
            }
        }

        resources.ThumbnailRequests.Update(resources.Context.Thumbnails, wantedPageNumbers);
    }

    /// <summary>
    /// Returns the JSON frame of the panel of <paramref name="containerId"/>: its visible pages with their tiles and
    /// placeholder thumbnails, or <see langword="null"/> when the panel has no document.
    /// </summary>
    [JSExport]
    public static string? GetFrame(string containerId)
    {
        if (!TryGetResources(containerId, out PdfPanelResources? resources) || resources.Context == null)
        {
            return null;
        }

        return FrameDtoConverter.CreateFrame(resources.Context, resources.Configuration.ThumbnailPlaceholderMode);
    }

    /// <summary>
    /// Applies the JSON view state <paramref name="input"/> to the panel of <paramref name="containerId"/>, renders it
    /// and returns the JSON view state after the render, or <see langword="null"/> when the panel has no document.
    /// </summary>
    [JSExport]
    public static string? RequestRedraw(string containerId, string input)
    {
        if (!_isInitialized)
        {
            return null;
        }

        if (!ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources) || resources.Context == null)
        {
            return null;
        }

        string? output = null;

        try
        {
            RedrawInputDto? state = RedrawDtoConverter.ReadInput(input);

            if (state == null)
            {
                return null;
            }

            resources.Context.VerticalOffset = state.VerticalOffset;
            resources.Context.HorizontalOffset = state.HorizontalOffset;
            resources.Context.ReferenceScale = PdfPanelContext.DefaultReferenceScale * state.DevicePixelScale;
            resources.Context.Scale = state.Scale * resources.Context.ReferenceScale;
            resources.Context.AutoScaleMode = RedrawDtoConverter.ReadAutoScaleMode(state.AutoScaleMode) ?? PdfPanelAutoScaleMode.NoAutoScale;
            resources.Context.PanelWidth = state.PanelWidth;
            resources.Context.PanelHeight = state.PanelHeight;

            ApplyZoomRequest(resources.Context, state.ZoomRequest);

            if (state.ForcePageSet > 0)
            {
                resources.Context.ScrollToPage(state.ForcePageSet);
            }

            resources.Context.Search.Query = state.SearchQuery;
            ApplyCurrentSearchResult(resources, resources.Context, state.CurrentSearchResult);

            if (state.PointerInside)
            {
                resources.Context.Input.PointerPosition = new PdfPoint(state.PointerX, state.PointerY);
            }
            else
            {
                resources.Context.Input.PointerPosition = null;
            }

            resources.Context.Input.PointerState = (state.PointerPressed) ?PdfPanelButtonState.Pressed : PdfPanelButtonState.Default;

            resources.Context.Synchronize();
            resources.Layers?.Synchronize();

            output = RedrawDtoConverter.CreateResult(resources, resources.Context);

            resources.Context.Render();
            UpdateThumbnailRequests(resources);
            FramePresented(containerId, FrameDtoConverter.CreateFrame(resources.Context, resources.Configuration.ThumbnailPlaceholderMode));
        }
#pragma warning disable CA1031
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error in container '{Id}'", containerId);
        }
#pragma warning restore CA1031

        return output;
    }

    /// <summary>
    /// Zooms <paramref name="context"/> by the <c>zoomRequest</c> of the redraw state: to its <c>scale</c> when set,
    /// otherwise one step in or out by the sign of its <c>step</c>, around its <c>centerX</c> and <c>centerY</c>.
    /// </summary>
    private static void ApplyZoomRequest(PdfPanelContext context, ZoomRequestDto? zoomRequest)
    {
        if (zoomRequest == null)
        {
            return;
        }

        if (zoomRequest.Scale != null)
        {
            context.Zoom(zoomRequest.Scale.Value * context.ReferenceScale, zoomRequest.CenterX, zoomRequest.CenterY);
        }
        else if (zoomRequest.Step > 0)
        {
            context.ZoomIn(zoomRequest.CenterX, zoomRequest.CenterY);
        }
        else
        {
            context.ZoomOut(zoomRequest.CenterX, zoomRequest.CenterY);
        }
    }

    /// <summary>
    /// Unsubscribes the panel from the search of its context and disposes the context.
    /// </summary>
    private static void DisposeContext(PdfPanelResources resources)
    {
        if (resources.Context == null)
        {
            return;
        }

        resources.Context.Actions.ActionRequested -= resources.OnActionRequested;
        resources.Context.Search.MatchesChanged -= resources.OnSearchMatchesChanged;
        resources.Context.Text.TextExtracted -= resources.OnTextExtracted;
        resources.Context.Tiles.TilesChanged -= resources.OnTilesChanged;
        resources.Context.Thumbnails.ThumbnailReady -= resources.OnThumbnailReady;
        resources.Context.Thumbnails.Cleared -= resources.OnThumbnailsCleared;

        if (resources.Thumbnails != null)
        {
            resources.Thumbnails.VisibleItemsChanged -= resources.OnVisibleThumbnailsChanged;
        }

        if (resources.Layers != null)
        {
            resources.Layers.PropertyChanged -= resources.OnLayersPropertyChanged;
        }

        foreach (PdfLayerViewModel layer in resources.LayerItems)
        {
            layer.PropertyChanged -= resources.OnLayersPropertyChanged;
        }

        resources.Outlines = null;
        resources.Layers = null;
        resources.Thumbnails = null;
        resources.Attachments = null;
        resources.OutlineItems.Clear();
        resources.ActionRequests.Clear();
        resources.Files.Clear();
        resources.FileHandles.Clear();
        resources.LayerItems.Clear();
        resources.ThumbnailRequests.Clear();
        resources.Context.Dispose();
    }

    /// <summary>
    /// Creates the view models of the outline, layers, thumbnails and attached files of the loaded document
    /// and subscribes the panel to the changes it sends to JS.
    /// </summary>
    private static void CreateViewModels(PdfPanelResources resources, PdfPanelDocument document, PdfPanelContext context)
    {
        resources.Outlines = new PdfOutlinesViewModel(document, context.Actions);
        resources.Layers = new PdfLayersViewModel(context.Layers);
        resources.Thumbnails = new PdfThumbnailsViewModel(context.Thumbnails, document, context.Actions);
        resources.Attachments = new PdfAttachmentsViewModel(document);
        resources.LayersChanged = true;

        resources.Layers.PropertyChanged += resources.OnLayersPropertyChanged;
        resources.Thumbnails.VisibleItemsChanged += resources.OnVisibleThumbnailsChanged;
    }

    /// <summary>
    /// Sets the current search match of <paramref name="context"/> from the <c>currentSearchResult</c> range of the redraw state,
    /// and scrolls to it when the range differs from the last one received.
    /// </summary>
    private static void ApplyCurrentSearchResult(PdfPanelResources resources, PdfPanelContext context, TextRangeDto? currentSearchResult)
    {
        PdfPanelTextRange? range = RedrawDtoConverter.ReadTextRange(currentSearchResult);
        PdfPanelSearchMatch? currentMatch = null;

        if (range != null)
        {
            foreach (PdfPanelSearchMatch match in context.Search.Matches)
            {
                if (match.Range == range.Value)
                {
                    currentMatch = match;
                    break;
                }
            }
        }

        context.Search.CurrentMatch = currentMatch;

        if (range == resources.CurrentSearchRange)
        {
            return;
        }

        resources.CurrentSearchRange = range;

        if (currentMatch != null)
        {
            context.ScrollToSearchMatch(currentMatch.Value);
        }
    }

    private static bool TryGetContext(string containerId, [NotNullWhen(true)] out PdfPanelContext? context)
    {
        context = null;

        if (!_isInitialized || !ResourcesMap.TryGetValue(containerId, out PdfPanelResources? resources) || resources.Context == null)
        {
            return false;
        }

        context = resources.Context;
        return true;
    }

    private static bool TryGetResources(string containerId, [NotNullWhen(true)] out PdfPanelResources? resources)
    {
        if (!_isInitialized || !ResourcesMap.TryGetValue(containerId, out resources) || resources.Context == null)
        {
            resources = null;
            return false;
        }

        return true;
    }

    [JSImport("framePresented", "canvasInterop.js")]
    private static partial void FramePresented(string containerId, string frame);

    [JSImport("scheduleRedraw", "canvasInterop.js")]
    internal static partial void ScheduleRedraw(string containerId);

    [JSImport("scheduleFrame", "canvasInterop.js")]
    internal static partial void ScheduleFrame(string containerId);

    [JSImport("thumbnailUpdated", "canvasInterop.js")]
    private static partial void ThumbnailUpdated(string containerId, int pageNumber, int canvasId);
}
