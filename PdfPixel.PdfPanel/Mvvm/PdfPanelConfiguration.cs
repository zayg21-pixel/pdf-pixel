using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Layout;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Text;
using PdfPixel.PdfPanel.Thumbnails;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace PdfPixel.PdfPanel.Mvvm;

/// <summary>
/// Settings of a panel, applied to a <see cref="PdfPanelContext"/> with <see cref="ApplyConfiguration"/>.
/// </summary>
public sealed class PdfPanelConfiguration : INotifyPropertyChanged
{
    internal const float DefaultPageCornerRadius = 0f;
    internal const PdfPanelThumbnailPlaceholderMode DefaultThumbnailPlaceholderMode = PdfPanelThumbnailPlaceholderMode.VisiblePages;

    internal static readonly PdfColor DefaultPanelBackgroundColor = new([211f / 255f, 211f / 255f, 211f / 255f]);

    private float _minScale = PdfPanelContext.DefaultMinScale;
    private float _maxScale = PdfPanelContext.DefaultMaxScale;
    private float _zoomStep = PdfPanelContext.DefaultZoomStep;
    private float _pageGap = PdfPanelVerticalLayout.DefaultPageGap;
    private PdfRectangle _layoutPadding = PdfPanelVerticalLayout.DefaultPadding;
    private PdfColor _panelBackgroundColor = DefaultPanelBackgroundColor;
    private float _pageCornerRadius = DefaultPageCornerRadius;
    private bool _extractAllText = PdfPanelText.DefaultExtractText;
    private PdfPaint _textSelectionPaint = PdfPanelText.DefaultSelectionPaint;
    private bool _searchMatchCase = PdfPanelSearch.DefaultMatchCase;
    private bool _searchMatchWholeWord = PdfPanelSearch.DefaultWholeWord;
    private bool _searchMatchDiacritics = PdfPanelSearch.DefaultMatchDiacritics;
    private PdfPaint _searchMatchPaint = PdfPanelSearch.DefaultMatchPaint;
    private PdfPaint _searchCurrentMatchPaint = PdfPanelSearch.DefaultCurrentMatchPaint;
    private float _contentSelectionBorderThickness = PdfPanelContent.DefaultSelectionBorderThickness;
    private PdfPaint _contentSelectionBorderPaint = PdfPanelContent.DefaultSelectionBorderPaint;
    private bool _allowTextSelection = PdfPanelText.DefaultAllowSelection;
    private bool _allowPageContentHover = PdfPanelContent.DefaultAllowHover;
    private bool _allowImageSelection = PdfPanelContent.DefaultAllowImageSelection;
    private bool _showSearchHighlights = PdfPanelSearch.DefaultShowHighlights;
    private bool _usePageThumbnails = PdfPanelThumbnails.DefaultUsePageThumbnails;
    private PdfIntegerSize _thumbnailRenderMaximumSize = PdfPanelThumbnails.DefaultRenderMaximumSize;
    private PdfPanelThumbnailPlaceholderMode _thumbnailPlaceholderMode = DefaultThumbnailPlaceholderMode;
    private bool _antialias = PdfPanelTileRequests.DefaultAntialias;
    private PdfColorantSeparation _colorantSeparation = PdfPanelTileRequests.DefaultColorantSeparation;
    private bool _applyTransferFunction = PdfPanelTileRequests.DefaultApplyTransferFunction;
    private int _tileSize = PdfPanelTileRequests.DefaultTileSize;
    private TimeSpan _scrollContentUpdateDelay = PdfPanelTileRequests.DefaultScrollContentUpdateDelay;
    private TimeSpan _zoomContentUpdateDelay = PdfPanelTileRequests.DefaultZoomContentUpdateDelay;
    private long _imageTileCacheCapacity = PdfPanelTileRequests.DefaultImageTileCacheCapacity;
    private long _wholeImageCacheCapacity = PdfPanelTileRequests.DefaultWholeImageCacheCapacity;
    private float _textCharacterHitRadius = PdfPanelText.DefaultCharacterHitRadius;
    private float _textLineMergeThreshold = PdfPanelText.DefaultLineMergeThreshold;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Configuration with the default settings.
    /// </summary>
    public static PdfPanelConfiguration Default { get; } = new();

    /// <summary>
    /// Minimum allowed zoom scale factor.
    /// </summary>
    public float MinScale
    {
        get => _minScale;
        set => SetProperty(ref _minScale, value, nameof(MinScale));
    }

    /// <summary>
    /// Maximum allowed zoom scale factor.
    /// </summary>
    public float MaxScale
    {
        get => _maxScale;
        set => SetProperty(ref _maxScale, value, nameof(MaxScale));
    }

    /// <summary>
    /// Proportional scale change of a single zoom step (e.g. 0.1 for 10%).
    /// </summary>
    public float ZoomStep
    {
        get => _zoomStep;
        set => SetProperty(ref _zoomStep, value, nameof(ZoomStep));
    }

    /// <summary>
    /// Gap between pages, in unscaled panel space.
    /// </summary>
    public float PageGap
    {
        get => _pageGap;
        set => SetProperty(ref _pageGap, value, nameof(PageGap));
    }

    /// <summary>
    /// Padding from the edges of the viewing area to the pages, in device pixels.
    /// </summary>
    public PdfRectangle LayoutPadding
    {
        get => _layoutPadding;
        set => SetProperty(ref _layoutPadding, value, nameof(LayoutPadding));
    }

    /// <summary>
    /// Background color of the panel drawn behind the pages, in DeviceRGB components.
    /// </summary>
    public PdfColor PanelBackgroundColor
    {
        get => _panelBackgroundColor;
        set => SetProperty(ref _panelBackgroundColor, value, nameof(PanelBackgroundColor));
    }

    /// <summary>
    /// Corner radius of the pages, in unscaled panel space.
    /// </summary>
    public float PageCornerRadius
    {
        get => _pageCornerRadius;
        set => SetProperty(ref _pageCornerRadius, value, nameof(PageCornerRadius));
    }

    /// <summary>
    /// Whether the words of every page are extracted, not only of the pages that are rendered.
    /// </summary>
    public bool ExtractAllText
    {
        get => _extractAllText;
        set => SetProperty(ref _extractAllText, value, nameof(ExtractAllText));
    }

    /// <summary>
    /// Paint the selected text is highlighted with.
    /// </summary>
    public PdfPaint TextSelectionPaint
    {
        get => _textSelectionPaint;
        set => SetProperty(ref _textSelectionPaint, value, nameof(TextSelectionPaint));
    }

    /// <summary>
    /// Whether letter case must match in search.
    /// </summary>
    public bool SearchMatchCase
    {
        get => _searchMatchCase;
        set => SetProperty(ref _searchMatchCase, value, nameof(SearchMatchCase));
    }

    /// <summary>
    /// Whether a search match must start and end on word boundaries.
    /// </summary>
    public bool SearchMatchWholeWord
    {
        get => _searchMatchWholeWord;
        set => SetProperty(ref _searchMatchWholeWord, value, nameof(SearchMatchWholeWord));
    }

    /// <summary>
    /// Whether diacritics must match in search.
    /// </summary>
    public bool SearchMatchDiacritics
    {
        get => _searchMatchDiacritics;
        set => SetProperty(ref _searchMatchDiacritics, value, nameof(SearchMatchDiacritics));
    }

    /// <summary>
    /// Paint the search matches are highlighted with.
    /// </summary>
    public PdfPaint SearchMatchPaint
    {
        get => _searchMatchPaint;
        set => SetProperty(ref _searchMatchPaint, value, nameof(SearchMatchPaint));
    }

    /// <summary>
    /// Paint the current search match is highlighted with.
    /// </summary>
    public PdfPaint SearchCurrentMatchPaint
    {
        get => _searchCurrentMatchPaint;
        set => SetProperty(ref _searchCurrentMatchPaint, value, nameof(SearchCurrentMatchPaint));
    }

    /// <summary>
    /// Width of the border drawn around the selected content, in device pixels.
    /// </summary>
    public float ContentSelectionBorderThickness
    {
        get => _contentSelectionBorderThickness;
        set => SetProperty(ref _contentSelectionBorderThickness, value, nameof(ContentSelectionBorderThickness));
    }

    /// <summary>
    /// Paint the color and alpha of the border drawn around the selected content come from.
    /// </summary>
    public PdfPaint ContentSelectionBorderPaint
    {
        get => _contentSelectionBorderPaint;
        set => SetProperty(ref _contentSelectionBorderPaint, value, nameof(ContentSelectionBorderPaint));
    }

    /// <summary>
    /// Whether text can be selected with the pointer.
    /// </summary>
    public bool AllowTextSelection
    {
        get => _allowTextSelection;
        set => SetProperty(ref _allowTextSelection, value, nameof(AllowTextSelection));
    }

    /// <summary>
    /// Whether the page content under the pointer is tracked.
    /// </summary>
    public bool AllowPageContentHover
    {
        get => _allowPageContentHover;
        set => SetProperty(ref _allowPageContentHover, value, nameof(AllowPageContentHover));
    }

    /// <summary>
    /// Whether images can be selected with the pointer.
    /// </summary>
    public bool AllowImageSelection
    {
        get => _allowImageSelection;
        set => SetProperty(ref _allowImageSelection, value, nameof(AllowImageSelection));
    }

    /// <summary>
    /// Whether the search matches are highlighted.
    /// </summary>
    public bool ShowSearchHighlights
    {
        get => _showSearchHighlights;
        set => SetProperty(ref _showSearchHighlights, value, nameof(ShowSearchHighlights));
    }

    /// <summary>
    /// Whether the page's embedded thumbnail image is used as its thumbnail when present.
    /// </summary>
    public bool UsePageThumbnails
    {
        get => _usePageThumbnails;
        set => SetProperty(ref _usePageThumbnails, value, nameof(UsePageThumbnails));
    }

    /// <summary>
    /// Size in pixels a rendered page thumbnail is fitted within, keeping its aspect ratio.
    /// </summary>
    public PdfIntegerSize ThumbnailRenderMaximumSize
    {
        get => _thumbnailRenderMaximumSize;
        set => SetProperty(ref _thumbnailRenderMaximumSize, value, nameof(ThumbnailRenderMaximumSize));
    }

    /// <summary>
    /// Pages whose thumbnails the host requests and draws in place of pages that have no content tiles yet; read by the
    /// host, not applied to the context.
    /// </summary>
    public PdfPanelThumbnailPlaceholderMode ThumbnailPlaceholderMode
    {
        get => _thumbnailPlaceholderMode;
        set => SetProperty(ref _thumbnailPlaceholderMode, value, nameof(ThumbnailPlaceholderMode));
    }

    /// <summary>
    /// Whether page content is antialiased.
    /// </summary>
    public bool Antialias
    {
        get => _antialias;
        set => SetProperty(ref _antialias, value, nameof(Antialias));
    }

    /// <summary>
    /// When page content is drawn with overprint and spot colorants, as a press would print it.
    /// </summary>
    public PdfColorantSeparation ColorantSeparation
    {
        get => _colorantSeparation;
        set => SetProperty(ref _colorantSeparation, value, nameof(ColorantSeparation));
    }

    /// <summary>
    /// Whether page content is drawn with the transfer functions it sets.
    /// </summary>
    public bool ApplyTransferFunction
    {
        get => _applyTransferFunction;
        set => SetProperty(ref _applyTransferFunction, value, nameof(ApplyTransferFunction));
    }

    /// <summary>
    /// Edge length of a single content tile, in device pixels.
    /// </summary>
    public int TileSize
    {
        get => _tileSize;
        set => SetProperty(ref _tileSize, value, nameof(TileSize));
    }

    /// <summary>
    /// Time a scrolled view waits before the content of the pages that stayed visible is decoded again.
    /// A page that comes into view is decoded at once.
    /// </summary>
    public TimeSpan ScrollContentUpdateDelay
    {
        get => _scrollContentUpdateDelay;
        set => SetProperty(ref _scrollContentUpdateDelay, value, nameof(ScrollContentUpdateDelay));
    }

    /// <summary>
    /// Time a zoomed view waits before the content of the pages that stayed visible is decoded again.
    /// A page that comes into view is decoded at once.
    /// </summary>
    public TimeSpan ZoomContentUpdateDelay
    {
        get => _zoomContentUpdateDelay;
        set => SetProperty(ref _zoomContentUpdateDelay, value, nameof(ZoomContentUpdateDelay));
    }

    /// <summary>
    /// Bytes of decoded image tiles the document keeps after a page's tiles or a thumbnail are rasterized.
    /// </summary>
    public long ImageTileCacheCapacity
    {
        get => _imageTileCacheCapacity;
        set => SetProperty(ref _imageTileCacheCapacity, value, nameof(ImageTileCacheCapacity));
    }

    /// <summary>
    /// Bytes of images decoded whole the document keeps after pages leave the panel's pages or a thumbnail is
    /// rasterized.
    /// </summary>
    public long WholeImageCacheCapacity
    {
        get => _wholeImageCacheCapacity;
        set => SetProperty(ref _wholeImageCacheCapacity, value, nameof(WholeImageCacheCapacity));
    }

    /// <summary>
    /// Distance from a character within which the pointer counts as being over it, in points at a zoom of 100%: the
    /// same distance on screen at every zoom.
    /// </summary>
    public float TextCharacterHitRadius
    {
        get => _textCharacterHitRadius;
        set => SetProperty(ref _textCharacterHitRadius, value, nameof(TextCharacterHitRadius));
    }

    /// <summary>
    /// Vertical distance between two characters, as a fraction of character height, within which they highlight as one strip.
    /// </summary>
    public float TextLineMergeThreshold
    {
        get => _textLineMergeThreshold;
        set => SetProperty(ref _textLineMergeThreshold, value, nameof(TextLineMergeThreshold));
    }

    /// <summary>
    /// Sets the settings on <paramref name="context"/>.
    /// </summary>
    public void ApplyConfiguration(PdfPanelContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.MinScale = MinScale;
        context.MaxScale = MaxScale;
        context.ZoomStep = ZoomStep;
        context.Layout.PageGap = PageGap;
        context.Layout.Padding = LayoutPadding;
        context.Text.ExtractText = ExtractAllText;
        context.Text.SelectionPaint = TextSelectionPaint;
        context.Text.AllowSelection = AllowTextSelection;
        context.Search.MatchCase = SearchMatchCase;
        context.Search.WholeWord = SearchMatchWholeWord;
        context.Search.MatchDiacritics = SearchMatchDiacritics;
        context.Search.MatchPaint = SearchMatchPaint;
        context.Search.CurrentMatchPaint = SearchCurrentMatchPaint;
        context.Search.ShowHighlights = ShowSearchHighlights;
        context.Content.SelectionBorderThickness = ContentSelectionBorderThickness;
        context.Content.SelectionBorderPaint = ContentSelectionBorderPaint;
        context.Content.AllowHover = AllowPageContentHover;
        context.Content.AllowImageSelection = AllowImageSelection;
        context.Thumbnails.UsePageThumbnails = UsePageThumbnails;
        context.Thumbnails.RenderMaximumSize = ThumbnailRenderMaximumSize;
        context.TileRequests.Antialias = Antialias;
        context.TileRequests.ColorantSeparation = ColorantSeparation;
        context.TileRequests.ApplyTransferFunction = ApplyTransferFunction;
        context.TileRequests.TileSize = TileSize;
        context.TileRequests.ScrollContentUpdateDelay = ScrollContentUpdateDelay;
        context.TileRequests.ZoomContentUpdateDelay = ZoomContentUpdateDelay;
        context.TileRequests.ImageTileCacheCapacity = ImageTileCacheCapacity;
        context.TileRequests.WholeImageCacheCapacity = WholeImageCacheCapacity;
        context.Text.CharacterHitRadius = TextCharacterHitRadius;
        context.Text.LineMergeThreshold = TextLineMergeThreshold;
    }

    private void SetProperty<T>(ref T field, T value, string propertyName)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
