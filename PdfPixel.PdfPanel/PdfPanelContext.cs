using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Actions;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Caret;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Forms;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Layers;
using PdfPixel.PdfPanel.Layout;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.PdfPanel.Text;
using PdfPixel.PdfPanel.Thumbnails;
using System;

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
    private IPdfPanelLayout _layout = new PdfPanelVerticalLayout();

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
        Touch = new PdfPanelTouch(this);
        Graphics = new PdfPanelGraphics(this);
        Caret = new PdfPanelCaret(this, Graphics);

        // Takes the pointer before the annotations it covers.
        PdfPanelDropDown dropDown = new(this, Input);
        Annotations = new PdfPanelAnnotations(this, document, Input, Graphics);
        Forms = new PdfPanelForms(this, Document, Input, Annotations, dropDown, Graphics);
        Text = new PdfPanelText(this, Document, Input, Caret, Graphics);
        Search = new PdfPanelSearch(this, Text, Document, Graphics);
        Content = new PdfPanelContent(Document, Input, Graphics);
        Layers = new PdfPanelLayers(Document);
        Thumbnails = new PdfPanelThumbnails(Document, _scheduler);
        Actions = new PdfPanelActions(this, Document, Annotations, Forms, Layers);
        Tiles = new PdfPanelTiles(this, Graphics, tileTargetFactory);
        TileRequests = new PdfPanelTileRequests(this, _scheduler, Tiles);
        Document.OptionalContentStates = Layers.Configuration?.ToStates();

        Document.PageTextExtracted += OnPageTextExtracted;
        Document.ExtractedContentCleared += OnExtractedContentCleared;
        Caret.Blinked += OnCaretBlinked;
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
    /// Touch input of the panel.
    /// </summary>
    public PdfPanelTouch Touch { get; }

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
    /// Focused form field and the changes the user makes to the form fields.
    /// </summary>
    public PdfPanelForms Forms { get; }

    /// <summary>
    /// Caret at the clicked place in the text.
    /// </summary>
    public PdfPanelCaret Caret { get; }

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
    /// Content tiles of the visible pages, which the host shows.
    /// </summary>
    public PdfPanelTiles Tiles { get; }

    /// <summary>
    /// Requests of the content tiles, with the settings the tiles are produced with.
    /// </summary>
    public PdfPanelTileRequests TileRequests { get; }

    /// <summary>
    /// Graphics drawn over the content of the pages.
    /// </summary>
    public PdfPanelGraphics Graphics { get; }

    /// <summary>
    /// Layout of the panel at the last <see cref="Render"/>, or <see langword="null"/> before the first one and after
    /// <see cref="Reset"/>.
    /// </summary>
    public PdfPanelFrame? Frame { get; private set; }

    /// <summary>
    /// Gets or sets the handler called at the end of every <see cref="Render"/>. Tiles rasterized later do not call it.
    /// </summary>
    public PdfPanelRenderedHandler? OnPanelRendered { get; set; }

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
        Forms.Synchronize();
        Caret.Synchronize();

        Text.Synchronize();
        Search.Synchronize();
        Content.Synchronize(Scale);
        Thumbnails.ChannelOrder = TileRequests.TileChannelOrder;
        Thumbnails.ImageTileCacheCapacity = TileRequests.ImageTileCacheCapacity;
        Thumbnails.WholeImageCacheCapacity = TileRequests.WholeImageCacheCapacity;
        _scheduler.SetTextExtractionSettings(Text.ExtractText);
    }

    /// <summary>
    /// Updates <see cref="Frame"/> and the tiles of the visible pages, and starts producing the tiles they still
    /// need.
    /// </summary>
    public void Render()
    {
        PdfOptionalContentStates? optionalContentStates = Layers.Configuration?.ToStates();

        if (Document.OptionalContentStates != optionalContentStates)
        {
            Document.OptionalContentStates = optionalContentStates;
            _scheduler.ClearExtractedContent();
            Thumbnails.Clear();
        }

        Frame = new PdfPanelFrame(this);
        ContentUpdateRequest? request = TileRequests.Update();
        Annotations.Update();
        Graphics.Update();
        Tiles.Draw();

        // Drawing takes the document locker, which the worker holds for long once it has the request.
        if (request != null)
        {
            TileRequests.SendContentRequest(request);
        }

        OnPanelRendered?.Invoke(Frame);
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
        Frame = null;
        TileRequests.Reset();
    }

    /// <summary>
    /// Maps a panel position to the visible page it falls on.
    /// </summary>
    public PdfPanelPointerPosition ResolvePointerPosition(in PdfPoint panelPosition)
    {
        PdfPanelFrame currentFrame = new(this);

        foreach (PdfPanelFramePage page in currentFrame.Pages)
        {
            if (page.PanelBounds.Contains(panelPosition))
            {
                PdfPoint pagePosition = page.ContentToPanel.Invert().MapPoint(panelPosition);

                return new PdfPanelPointerPosition(panelPosition, new PdfPanelPagePoint(page.Page.PageNumber, pagePosition));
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
        DrawGraphics();
    }

    private void OnExtractedContentCleared(object? sender, ExtractedContentClearedEventArgs args)
    {
        if ((args.ContentTypes & CachedContentType.Words) != 0)
        {
            Text.OnExtractedContentCleared();
            Search.OnExtractedContentCleared();
            DrawGraphics();
        }
    }

    private void OnCaretBlinked(object? sender, EventArgs args) => DrawGraphics();

    /// <summary>
    /// Draws the changed graphics without a <see cref="Render"/>.
    /// </summary>
    private void DrawGraphics()
    {
        Graphics.Compose();
        Tiles.Draw();
    }

    private static float Clamp(float value, float min, float max)
        => Math.Max(min, Math.Min(max, value));

    /// <inheritdoc />
    public void Dispose()
    {
        Document.PageTextExtracted -= OnPageTextExtracted;
        Document.ExtractedContentCleared -= OnExtractedContentCleared;
        Caret.Blinked -= OnCaretBlinked;

        TileRequests.Dispose();
        Tiles.Dispose();
        Thumbnails.Dispose();
        Forms.Dispose();
        Caret.Dispose();
        Annotations.Dispose();
        Text.Dispose();
        Content.Dispose();
    }
}
