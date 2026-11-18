using PdfPixel.Annotations;
using PdfPixel.Annotations.Icons;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Content;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Text;
using PdfPixel.PdfPanel.Thumbnails;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// Shows the visible pages of a <see cref="PdfPanelContext"/> as retained visuals: one per page, drawn in page content
/// coordinates and placed on the panel by its transform, holding the page's shadow, the paper, the thumbnail placeholder
/// and the content tiles of <see cref="PdfPanelContext.Tiles"/>, under the visible part of its search matches and text
/// selection, highlighted. Scrolling changes only the transforms and the visible highlights; a page is drawn again when
/// its tiles change.
/// </summary>
internal sealed class WpfPanelPages
{
    private const double ShadowBlurRadius = 9;
    private const double ShadowOpacity = 0.6;
    private const byte ShadowGray = 128;

    /// <summary>
    /// The share of the shadow's opacity at each step of equal length from the page edge to the end of the blur radius:
    /// the tail of a Gaussian blur of the page edge whose standard deviation is a third of the radius.
    /// </summary>
    private static readonly double[] ShadowProfile = [0.5, 0.227, 0.067, 0.012, 0];

    private static readonly LinearGradientBrush TopShadowBrush = CreateEdgeShadowBrush(new Point(0, 1), new Point(0, 0));
    private static readonly LinearGradientBrush BottomShadowBrush = CreateEdgeShadowBrush(new Point(0, 0), new Point(0, 1));
    private static readonly LinearGradientBrush LeftShadowBrush = CreateEdgeShadowBrush(new Point(1, 0), new Point(0, 0));
    private static readonly LinearGradientBrush RightShadowBrush = CreateEdgeShadowBrush(new Point(0, 0), new Point(1, 0));

    private static readonly DrawingGroup? NormalBubbleDrawing = CreateBubbleDrawing(PdfAnnotationVisualStateKind.Normal);
    private static readonly DrawingGroup? RolloverBubbleDrawing = CreateBubbleDrawing(PdfAnnotationVisualStateKind.Rollover);
    private static readonly DrawingGroup? DownBubbleDrawing = CreateBubbleDrawing(PdfAnnotationVisualStateKind.Down);

    private readonly Dictionary<int, WpfPageVisual> _visuals = [];
    private readonly HashSet<int> _changedPageNumbers = [];
    private PdfPanelContext? _context;
    private PdfPanelThumbnailPlaceholderMode _placeholderMode;
    private Point? _hostScale;
    private RadialGradientBrush[]? _cornerShadowBrushes;
    private double? _cornerShadowInnerOffset;
    private PdfAnnotationPopup? _drawnActiveAnnotation;
    private PdfPanelPointerState _drawnActiveAnnotationState;
    private PdfPanelImageContentItem? _drawnSelectedImage;

    /// <summary>
    /// Gets the factory of the targets the tiles are drawn on, which the context is created with.
    /// </summary>
    public WpfRasterTargetFactory TileTargetFactory { get; } = new();

    /// <summary>
    /// Gets the factory of the targets the placeholder thumbnails of the visible pages are drawn on.
    /// </summary>
    public WpfRasterTargetFactory PlaceholderTargetFactory { get; } = new();

    /// <summary>
    /// Gets the visual holding the visuals of the visible pages.
    /// </summary>
    public ContainerVisual Visual { get; } = new();

    /// <summary>
    /// Shows the pages of <paramref name="context"/>, dropping everything shown for the previous context.
    /// </summary>
    public void Attach(PdfPanelContext context)
    {
        if (context == null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        Detach();

        _context = context;
        _context.Tiles.TilesChanged += OnTilesChanged;
        _context.Text.SelectionChanged += OnSelectionChanged;
        _context.Search.HighlightsChanged += OnSearchHighlightsChanged;
    }

    /// <summary>
    /// Stops showing the pages of the attached context, releasing their placeholder requests.
    /// </summary>
    public void Detach()
    {
        if (_context != null)
        {
            _context.Tiles.TilesChanged -= OnTilesChanged;
            _context.Text.SelectionChanged -= OnSelectionChanged;
            _context.Search.HighlightsChanged -= OnSearchHighlightsChanged;
            _context = null;
        }

        foreach (WpfPageVisual pageVisual in _visuals.Values)
        {
            ReleasePlaceholder(pageVisual);
        }

        Visual.Children.Clear();
        _visuals.Clear();
        _changedPageNumbers.Clear();
    }

    /// <summary>
    /// Brings the page visuals to the visible pages of the attached context after its render: adds and removes visuals,
    /// places each by its page's transform from page content coordinates to host units, offset by
    /// <paramref name="snapOffset"/> to whole device pixels, and draws again the pages whose drawing changed.
    /// </summary>
    /// <param name="hostScale">Scale from host units to device pixels.</param>
    /// <param name="snapOffset">Offset, in host units, that puts the panel's origin on a whole device pixel.</param>
    /// <param name="placeholderMode">Pages whose thumbnails are drawn in place of missing tiles.</param>
    public void Update(Point hostScale, Vector snapOffset, PdfPanelThumbnailPlaceholderMode placeholderMode)
    {
        if (_context == null)
        {
            return;
        }

        _placeholderMode = placeholderMode;
        _hostScale = hostScale;

        HashSet<int> visiblePageNumbers = [];

        foreach (PdfPanelFramePage framePage in _context.VisiblePages)
        {
            visiblePageNumbers.Add(framePage.PageNumber);

            if (!_visuals.TryGetValue(framePage.PageNumber, out WpfPageVisual? pageVisual))
            {
                pageVisual = new WpfPageVisual(framePage);
                _visuals.Add(framePage.PageNumber, pageVisual);
                Visual.Children.Add(pageVisual.Root);
            }

            pageVisual.FramePage = framePage;

            MatrixTransform pageTransform = CreatePageTransform(framePage.ContentToPanel, hostScale, snapOffset);
            pageVisual.Content.Transform = pageTransform;
            pageVisual.Highlights.Transform = pageTransform;
            pageVisual.Overlay.Transform = pageTransform;

            UpdatePlaceholder(pageVisual);

            if (pageVisual.DrawnScale != _context.Scale
                || pageVisual.DrawnHostScale != hostScale
                || pageVisual.DrawnCornerRadius != _context.Renderer.PageCornerRadius
                || pageVisual.DrawnPlaceholderMode != _placeholderMode)
            {
                _changedPageNumbers.Add(framePage.PageNumber);
            }
        }

        List<int> hiddenPageNumbers = [];

        foreach (int pageNumber in _visuals.Keys)
        {
            if (!visiblePageNumbers.Contains(pageNumber))
            {
                hiddenPageNumbers.Add(pageNumber);
            }
        }

        foreach (int pageNumber in hiddenPageNumbers)
        {
            WpfPageVisual hiddenVisual = _visuals[pageNumber];
            ReleasePlaceholder(hiddenVisual);
            Visual.Children.Remove(hiddenVisual.Root);
            _visuals.Remove(pageNumber);
        }

        DrawChangedPages();

        foreach (WpfPageVisual pageVisual in _visuals.Values)
        {
            if (IsHighlightRegionChanged(pageVisual, GetVisibleRegion(_context, pageVisual.FramePage)))
            {
                DrawHighlights(pageVisual);
            }
        }

        PdfAnnotationPopup? activeAnnotation = _context.Annotations.ActiveAnnotation;
        PdfPanelPointerState activeAnnotationState = _context.Annotations.ActiveAnnotationState;

        if (activeAnnotation != _drawnActiveAnnotation || activeAnnotationState != _drawnActiveAnnotationState)
        {
            PdfAnnotationPopup? previousAnnotation = _drawnActiveAnnotation;

            _drawnActiveAnnotation = activeAnnotation;
            _drawnActiveAnnotationState = activeAnnotationState;

            DrawOverlay(previousAnnotation?.PageAnnotation.Page.PageNumber);
            DrawOverlay(activeAnnotation?.PageAnnotation.Page.PageNumber);
        }

        PdfPanelImageContentItem? selectedImage = _context.Content.SelectedImage;

        if (selectedImage != _drawnSelectedImage)
        {
            PdfPanelImageContentItem? previousImage = _drawnSelectedImage;

            _drawnSelectedImage = selectedImage;

            DrawOverlay(previousImage?.PageNumber);
            DrawOverlay(selectedImage?.PageNumber);
        }
    }

    /// <summary>
    /// Draws again the overlay of the given page when it is visible.
    /// </summary>
    private void DrawOverlay(int? pageNumber)
    {
        if (pageNumber != null && _visuals.TryGetValue(pageNumber.Value, out WpfPageVisual? pageVisual))
        {
            DrawOverlay(pageVisual);
        }
    }

    /// <summary>
    /// Draws the user interface of the page of <paramref name="pageVisual"/> into its overlay: the bubbles of its
    /// annotations, the bubble icon of the annotation's pointer state scaled into its bubble square and turned upright
    /// against the page rotation, and the border of the selected image.
    /// </summary>
    private void DrawOverlay(WpfPageVisual pageVisual)
    {
        if (_context == null)
        {
            return;
        }

        float scale = _context.Scale;
        int rotation = pageVisual.FramePage.Rotation;
        PdfAnnotationPopup? activeAnnotation = _context.Annotations.ActiveAnnotation;

        using DrawingContext drawingContext = pageVisual.Overlay.RenderOpen();

        foreach (PdfAnnotationPopup popup in _context.Document.Pages[pageVisual.FramePage.PageNumber - 1].Popups)
        {
            PdfRectangle? rectangle = popup.GetBubbleRectangle(scale, _context.ReferenceScale);
            DrawingGroup? bubbleDrawing = GetBubbleDrawing(popup == activeAnnotation, _context.Annotations.ActiveAnnotationState);

            if (rectangle == null || bubbleDrawing == null)
            {
                continue;
            }

            Matrix bubbleMatrix = new(rectangle.Value.Width, 0, 0, rectangle.Value.Height, rectangle.Value.Left, rectangle.Value.Top);
            bubbleMatrix.RotateAt(-rotation, rectangle.Value.MidX, rectangle.Value.MidY);

            MatrixTransform bubbleTransform = new(bubbleMatrix);
            bubbleTransform.Freeze();

            drawingContext.PushTransform(bubbleTransform);
            drawingContext.DrawDrawing(bubbleDrawing);
            drawingContext.Pop();
        }

        PdfPanelContent content = _context.Content;
        PdfPanelImageContentItem? selectedImage = content.SelectedImage;

        if (selectedImage != null && selectedImage.PageNumber == pageVisual.FramePage.PageNumber)
        {
            SolidColorBrush borderBrush = new(ToMediaColor(content.SelectionBorderColor));
            borderBrush.Freeze();

            Pen borderPen = new(borderBrush, content.SelectionBorderThickness / scale);
            borderPen.Freeze();

            PdfRectangle bounds = selectedImage.BoundingBox;
            drawingContext.DrawRectangle(null, borderPen, new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height));
        }
    }

    /// <summary>
    /// Returns the bubble drawing of an annotation: in <paramref name="activeState"/> when it is the active annotation,
    /// otherwise the normal one; <see langword="null"/> when the core library has no bubble icon.
    /// </summary>
    private static DrawingGroup? GetBubbleDrawing(bool isActive, PdfPanelPointerState activeState)
    {
        if (!isActive)
        {
            return NormalBubbleDrawing;
        }

        return activeState switch
        {
            PdfPanelPointerState.Hovered => RolloverBubbleDrawing,
            PdfPanelPointerState.Pressed => DownBubbleDrawing,
            _ => NormalBubbleDrawing
        };
    }

    /// <summary>
    /// Returns the drawing of the core library's bubble icon in <paramref name="state"/> in the bubble colors, or
    /// <see langword="null"/> when it has none.
    /// </summary>
    private static DrawingGroup? CreateBubbleDrawing(PdfAnnotationVisualStateKind state)
    {
        PdfAnnotationIconDefinition? icon = PdfAnnotationGraphics.GetAnnotationBubbleIcon(state);

        if (icon == null)
        {
            return null;
        }

        return WpfAnnotationIconConverter.CreateDrawing(icon, ToMediaColor(PdfAnnotationPopup.BubbleBorderColor), ToMediaColor(PdfAnnotationPopup.BubbleBackgroundColor));
    }

    /// <summary>
    /// Requests the thumbnail of the page of <paramref name="pageVisual"/> as its placeholder while placeholders are
    /// drawn, and releases it when they are not.
    /// </summary>
    private void UpdatePlaceholder(WpfPageVisual pageVisual)
    {
        if (_context == null)
        {
            return;
        }

        if (_placeholderMode == PdfPanelThumbnailPlaceholderMode.None)
        {
            ReleasePlaceholder(pageVisual);
        }
        else if (pageVisual.PlaceholderRequest == null)
        {
            pageVisual.PlaceholderRequest = _context.Thumbnails.Request(pageVisual.FramePage.PageNumber, PlaceholderTargetFactory);
            pageVisual.PlaceholderRequest.Ready += OnPlaceholderReady;
        }
    }

    private void ReleasePlaceholder(WpfPageVisual pageVisual)
    {
        if (pageVisual.PlaceholderRequest == null)
        {
            return;
        }

        pageVisual.PlaceholderRequest.Ready -= OnPlaceholderReady;
        pageVisual.PlaceholderRequest.Dispose();
        pageVisual.PlaceholderRequest = null;
    }

    /// <summary>
    /// Returns the drawing of the shadow around the rounded <paramref name="pageRect"/>, fading out over
    /// <paramref name="blur"/>: gradient edges between the corners and radial gradient corners around the corner
    /// radius, aliased so neighboring parts share their edges. The page covers the inside.
    /// </summary>
    private DrawingGroup CreateShadowDrawing(Rect pageRect, double radius, double blur)
    {
        RadialGradientBrush[] cornerBrushes = GetCornerShadowBrushes(radius / (radius + blur));
        double cornerSize = radius + blur;
        double edgeWidth = pageRect.Width - (2 * radius);
        double edgeHeight = pageRect.Height - (2 * radius);

        DrawingGroup shadowDrawing = new();
        RenderOptions.SetEdgeMode(shadowDrawing, EdgeMode.Aliased);

        using (DrawingContext drawingContext = shadowDrawing.Open())
        {
            drawingContext.DrawRectangle(TopShadowBrush, null, new Rect(pageRect.Left + radius, pageRect.Top - blur, edgeWidth, blur));
            drawingContext.DrawRectangle(BottomShadowBrush, null, new Rect(pageRect.Left + radius, pageRect.Bottom, edgeWidth, blur));
            drawingContext.DrawRectangle(LeftShadowBrush, null, new Rect(pageRect.Left - blur, pageRect.Top + radius, blur, edgeHeight));
            drawingContext.DrawRectangle(RightShadowBrush, null, new Rect(pageRect.Right, pageRect.Top + radius, blur, edgeHeight));
            drawingContext.DrawRectangle(cornerBrushes[0], null, new Rect(pageRect.Left - blur, pageRect.Top - blur, cornerSize, cornerSize));
            drawingContext.DrawRectangle(cornerBrushes[1], null, new Rect(pageRect.Right - radius, pageRect.Top - blur, cornerSize, cornerSize));
            drawingContext.DrawRectangle(cornerBrushes[2], null, new Rect(pageRect.Right - radius, pageRect.Bottom - radius, cornerSize, cornerSize));
            drawingContext.DrawRectangle(cornerBrushes[3], null, new Rect(pageRect.Left - blur, pageRect.Bottom - radius, cornerSize, cornerSize));
        }

        return shadowDrawing;
    }

    /// <summary>
    /// Returns the brushes of the top-left, top-right, bottom-right and bottom-left shadow corners whose gradients start
    /// at <paramref name="innerOffset"/> of their radius, the corner radius, kept while the offset stays the same.
    /// </summary>
    private RadialGradientBrush[] GetCornerShadowBrushes(double innerOffset)
    {
        if (_cornerShadowBrushes == null || _cornerShadowInnerOffset != innerOffset)
        {
            _cornerShadowBrushes = new RadialGradientBrush[]
            {
                CreateCornerShadowBrush(new Point(1, 1), innerOffset),
                CreateCornerShadowBrush(new Point(0, 1), innerOffset),
                CreateCornerShadowBrush(new Point(0, 0), innerOffset),
                CreateCornerShadowBrush(new Point(1, 0), innerOffset)
            };
            _cornerShadowInnerOffset = innerOffset;
        }

        return _cornerShadowBrushes;
    }

    /// <summary>
    /// Returns a frozen brush fading the shadow out from <paramref name="startPoint"/> to <paramref name="endPoint"/> of
    /// the rectangle it fills.
    /// </summary>
    private static LinearGradientBrush CreateEdgeShadowBrush(Point startPoint, Point endPoint)
    {
        LinearGradientBrush brush = new(CreateShadowStops(0), startPoint, endPoint);
        brush.Freeze();

        return brush;
    }

    /// <summary>
    /// Returns a frozen brush fading the shadow out around <paramref name="center"/> of the square it fills, from
    /// <paramref name="innerOffset"/> of the square's side to the whole side.
    /// </summary>
    private static RadialGradientBrush CreateCornerShadowBrush(Point center, double innerOffset)
    {
        RadialGradientBrush brush = new(CreateShadowStops(innerOffset))
        {
            Center = center,
            GradientOrigin = center,
            RadiusX = 1,
            RadiusY = 1
        };
        brush.Freeze();

        return brush;
    }

    /// <summary>
    /// Returns the stops of <see cref="ShadowProfile"/> spread evenly from <paramref name="startOffset"/> to the end of
    /// the gradient.
    /// </summary>
    private static GradientStopCollection CreateShadowStops(double startOffset)
    {
        GradientStopCollection stops = new(ShadowProfile.Length);

        for (int index = 0; index < ShadowProfile.Length; index++)
        {
            double offset = startOffset + ((1 - startOffset) * index / (ShadowProfile.Length - 1));
            var alpha = (byte)Math.Round(255 * ShadowOpacity * ShadowProfile[index]);

            stops.Add(new GradientStop(System.Windows.Media.Color.FromArgb(alpha, ShadowGray, ShadowGray, ShadowGray), offset));
        }

        return stops;
    }

    /// <summary>
    /// Returns <paramref name="cornerRadius"/> limited to half the shorter side of <paramref name="rectangle"/>, zero
    /// when it is not positive.
    /// </summary>
    private static double GetCornerRadius(in PdfRectangle rectangle, float cornerRadius)
        => Math.Max(0, Math.Min(cornerRadius, Math.Min(rectangle.Width, rectangle.Height) / 2));

    private static MatrixTransform CreatePageTransform(in PdfMatrix contentToPanel, Point hostScale, Vector snapOffset)
    {
        Matrix matrix = new(contentToPanel.ScaleX, contentToPanel.SkewY, contentToPanel.SkewX, contentToPanel.ScaleY, contentToPanel.TranslateX, contentToPanel.TranslateY);
        matrix.Scale(1 / hostScale.X, 1 / hostScale.Y);
        matrix.Translate(snapOffset.X, snapOffset.Y);

        MatrixTransform transform = new(matrix);
        transform.Freeze();

        return transform;
    }

    private void OnTilesChanged(object? sender, PdfPanelTilesChangedEventArgs args)
    {
        _changedPageNumbers.Add(args.PageNumber);
        DrawChangedPages();
    }

    private void OnPlaceholderReady(object? sender, EventArgs args)
    {
        if (sender is PdfPanelThumbnailRequest request)
        {
            _changedPageNumbers.Add(request.PageNumber);
            DrawChangedPages();
        }
    }

    private void OnSelectionChanged(object? sender, PdfPanelSelectionChangedEventArgs args)
    {
        if (_visuals.TryGetValue(args.PageNumber, out WpfPageVisual? pageVisual))
        {
            DrawSelection(pageVisual);
        }
    }

    private void OnSearchHighlightsChanged(object? sender, PdfPanelSearchHighlightsChangedEventArgs args)
    {
        if (_visuals.TryGetValue(args.PageNumber, out WpfPageVisual? pageVisual))
        {
            DrawSearchHighlights(pageVisual);
        }
    }

    private void DrawChangedPages()
    {
        foreach (int pageNumber in _changedPageNumbers)
        {
            if (_visuals.TryGetValue(pageNumber, out WpfPageVisual? pageVisual))
            {
                DrawPage(pageVisual);
            }
        }

        _changedPageNumbers.Clear();
    }

    /// <summary>
    /// Draws the page of <paramref name="pageVisual"/> in page content coordinates: its shadow, as wide in host units at
    /// any scale, and over it the paper, the thumbnail placeholder and the tiles, clipped to the page.
    /// </summary>
    private void DrawPage(WpfPageVisual pageVisual)
    {
        if (_context == null || _hostScale == null)
        {
            return;
        }

        PdfPanelFramePage framePage = pageVisual.FramePage;
        float scale = _context.Scale;
        float cornerRadius = _context.Renderer.PageCornerRadius;
        PdfPanelThumbnailPlaceholderMode placeholderMode = _placeholderMode;
        PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, framePage.Size.Width, framePage.Size.Height);
        PdfRectangle snappedBounds = PdfSnapGrid.SnapToWholeDevicePixels(pageBounds, framePage.ContentToPanel);
        Rect pageRect = new(snappedBounds.Left, snappedBounds.Top, snappedBounds.Width, snappedBounds.Height);
        double radius = GetCornerRadius(snappedBounds, cornerRadius);

        RectangleGeometry clip = new(pageRect, radius, radius);
        clip.Freeze();

        DrawingGroup pageDrawing = new() { ClipGeometry = clip };

        using (DrawingContext drawingContext = pageDrawing.Open())
        {
            drawingContext.DrawRectangle(Brushes.White, null, pageRect);

            PdfPanelThumbnailRequest? placeholder = pageVisual.PlaceholderRequest;

            if (placeholder?.Target is WpfPdfPanelRasterTarget thumbnail && placeholder.Size != null)
            {
                drawingContext.DrawDrawing(CreatePlaceholderDrawing(thumbnail, placeholder.Size.Value, pageRect));
            }

            drawingContext.DrawDrawing(CreateTilesDrawing(_context.Tiles.GetTiles(framePage)));
        }

        double blur = ShadowBlurRadius * _hostScale.Value.X / scale;

        using (DrawingContext drawingContext = pageVisual.Content.RenderOpen())
        {
            drawingContext.DrawDrawing(CreateShadowDrawing(pageRect, radius, blur));
            drawingContext.DrawDrawing(pageDrawing);
        }

        pageVisual.PageDrawing = pageDrawing;
        pageVisual.DrawnScale = scale;
        pageVisual.DrawnHostScale = _hostScale;
        pageVisual.DrawnCornerRadius = cornerRadius;
        pageVisual.DrawnPlaceholderMode = placeholderMode;

        DrawHighlights(pageVisual);
        DrawOverlay(pageVisual);
    }

    /// <summary>
    /// Draws every highlight layer of the page of <paramref name="pageVisual"/>.
    /// </summary>
    private void DrawHighlights(WpfPageVisual pageVisual)
    {
        DrawSearchHighlights(pageVisual);
        DrawSelection(pageVisual);
    }

    /// <summary>
    /// Draws the search match and current search match highlights of the page of <paramref name="pageVisual"/>.
    /// </summary>
    private void DrawSearchHighlights(WpfPageVisual pageVisual)
    {
        if (_context == null)
        {
            return;
        }

        int pageNumber = pageVisual.FramePage.PageNumber;
        PdfPanelSearch search = _context.Search;

        DrawHighlight(pageVisual, pageVisual.SearchMatches, search.GetMatchStrips(pageNumber), search.MatchColor);
        DrawHighlight(pageVisual, pageVisual.CurrentSearchMatch, search.GetCurrentMatchStrips(pageNumber), search.CurrentMatchColor);
    }

    /// <summary>
    /// Draws the text selection highlight of the page of <paramref name="pageVisual"/>.
    /// </summary>
    private void DrawSelection(WpfPageVisual pageVisual)
    {
        if (_context == null)
        {
            return;
        }

        IReadOnlyList<PdfRectangle> strips = _context.Text.GetSelectionStrips(pageVisual.FramePage.PageNumber);
        DrawHighlight(pageVisual, pageVisual.Selection, strips, _context.Text.SelectionColor);
    }

    /// <summary>
    /// Draws the page drawing of <paramref name="pageVisual"/> again into the visual of <paramref name="layer"/>,
    /// clipped to <paramref name="strips"/> within the visible region of the page, with its effect in
    /// <paramref name="color"/>; clears the visual and removes the effect when there are no strips. The effect renders
    /// the whole visual it is set on, so the visual holds only the visible highlighted part.
    /// </summary>
    private void DrawHighlight(WpfPageVisual pageVisual, WpfHighlightLayer layer, IReadOnlyList<PdfRectangle> strips, in PdfRgbaColor color)
    {
        if (_context == null || pageVisual.PageDrawing == null)
        {
            return;
        }

        if (strips.Count == 0)
        {
            ClearHighlight(layer);
        }
        else
        {
            Rect visibleRegion = GetVisibleRegion(_context, pageVisual.FramePage);
            StreamGeometry stripsGeometry = new() { FillRule = FillRule.Nonzero };

            using (StreamGeometryContext geometryContext = stripsGeometry.Open())
            {
                foreach (PdfRectangle strip in strips)
                {
                    geometryContext.BeginFigure(new Point(strip.Left, strip.Top), isFilled: true, isClosed: true);
                    geometryContext.LineTo(new Point(strip.Right, strip.Top), isStroked: false, isSmoothJoin: false);
                    geometryContext.LineTo(new Point(strip.Right, strip.Bottom), isStroked: false, isSmoothJoin: false);
                    geometryContext.LineTo(new Point(strip.Left, strip.Bottom), isStroked: false, isSmoothJoin: false);
                }
            }

            stripsGeometry.Freeze();

            RectangleGeometry visibleGeometry = new(visibleRegion);
            visibleGeometry.Freeze();

            using (DrawingContext drawingContext = layer.Visual.RenderOpen())
            {
                drawingContext.PushClip(visibleGeometry);
                drawingContext.PushClip(stripsGeometry);
                drawingContext.DrawDrawing(pageVisual.PageDrawing);
                drawingContext.Pop();
                drawingContext.Pop();
            }

            layer.Effect.Color = ToMediaColor(color);
            layer.Visual.Effect = layer.Effect;
            layer.DrawnRegion = visibleRegion;
        }
    }

    /// <summary>
    /// Clears the visual of <paramref name="layer"/> and removes its effect, when it has something drawn.
    /// </summary>
    private static void ClearHighlight(WpfHighlightLayer layer)
    {
        if (layer.DrawnRegion == null)
        {
            return;
        }

        DrawingContext drawingContext = layer.Visual.RenderOpen();
        drawingContext.Close();

        layer.Visual.Effect = null;
        layer.DrawnRegion = null;
    }

    /// <summary>
    /// Returns whether a highlight layer of <paramref name="pageVisual"/> has something drawn clipped to another region
    /// than <paramref name="visibleRegion"/>.
    /// </summary>
    private static bool IsHighlightRegionChanged(WpfPageVisual pageVisual, Rect visibleRegion)
    {
        return IsHighlightRegionChanged(pageVisual.SearchMatches, visibleRegion)
            || IsHighlightRegionChanged(pageVisual.CurrentSearchMatch, visibleRegion)
            || IsHighlightRegionChanged(pageVisual.Selection, visibleRegion);
    }

    private static bool IsHighlightRegionChanged(WpfHighlightLayer layer, Rect visibleRegion)
        => layer.DrawnRegion != null && layer.DrawnRegion != visibleRegion;

    /// <summary>
    /// Returns the part of the panel of <paramref name="context"/>, one pixel wider on every side, in the content
    /// coordinates of <paramref name="framePage"/>.
    /// </summary>
    private static Rect GetVisibleRegion(PdfPanelContext context, in PdfPanelFramePage framePage)
    {
        PdfRectangle panelRect = PdfRectangle.FromLocationAndSize(-1, -1, context.PanelWidth + 2, context.PanelHeight + 2);
        PdfRectangle visibleContent = framePage.ContentToPanel.Invert().MapRect(panelRect);

        return new Rect(visibleContent.Left, visibleContent.Top, visibleContent.Width, visibleContent.Height);
    }

    private static System.Windows.Media.Color ToMediaColor(in PdfRgbaColor color)
        => System.Windows.Media.Color.FromArgb(ToColorByte(color.Alpha), ToColorByte(color.Red), ToColorByte(color.Green), ToColorByte(color.Blue));

    private static byte ToColorByte(float component) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, component)) * 255f);

    /// <summary>
    /// Returns the drawing of the thumbnail of <paramref name="thumbnailSize"/> at the top-left corner of
    /// <paramref name="thumbnail"/> stretched over <paramref name="pageRect"/>, scaled linearly, the rest of the target
    /// cut off.
    /// </summary>
    private static DrawingGroup CreatePlaceholderDrawing(WpfPdfPanelRasterTarget thumbnail, in PdfIntegerSize thumbnailSize, Rect pageRect)
    {
        RectangleGeometry clip = new(pageRect);
        clip.Freeze();

        Rect targetRect = new(
            pageRect.X,
            pageRect.Y,
            pageRect.Width * thumbnail.Width / thumbnailSize.Width,
            pageRect.Height * thumbnail.Height / thumbnailSize.Height);

        DrawingGroup drawing = new();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.Linear);

        using (DrawingContext drawingContext = drawing.Open())
        {
            drawingContext.PushClip(clip);
            drawingContext.DrawImage(thumbnail.Bitmap, targetRect);
            drawingContext.Pop();
        }

        return drawing;
    }

    /// <summary>
    /// Returns the drawing of <paramref name="tiles"/> in their order over their destinations, which lie on whole
    /// pixels, so their edges are aliased.
    /// </summary>
    private static DrawingGroup CreateTilesDrawing(IReadOnlyList<PdfPanelTile> tiles)
    {
        DrawingGroup drawing = new();
        RenderOptions.SetEdgeMode(drawing, EdgeMode.Aliased);
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.Linear);

        using (DrawingContext drawingContext = drawing.Open())
        {
            foreach (PdfPanelTile tile in tiles)
            {
                var target = (WpfPdfPanelRasterTarget)tile.Target;
                Rect destination = new(tile.Destination.Left, tile.Destination.Top, tile.Destination.Width, tile.Destination.Height);

                drawingContext.DrawImage(target.Bitmap, destination);
            }
        }

        return drawing;
    }
}
