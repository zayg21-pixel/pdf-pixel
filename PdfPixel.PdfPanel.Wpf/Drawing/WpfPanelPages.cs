using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Mvvm;
using PdfPixel.PdfPanel.Rendering;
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
/// and the content tiles of <see cref="PdfPanelContext.Tiles"/>. Scrolling changes only the transforms; a page is drawn
/// again when its tiles change.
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

    private readonly Dictionary<int, WpfPageVisual> _visuals = [];
    private readonly HashSet<int> _changedPageNumbers = [];
    private PdfPanelContext? _context;
    private PdfPanelConfiguration _configuration = PdfPanelConfiguration.Default;
    private Point? _hostScale;
    private RadialGradientBrush[]? _cornerShadowBrushes;
    private double? _cornerShadowInnerOffset;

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
    }

    /// <summary>
    /// Stops showing the pages of the attached context, releasing their placeholder requests.
    /// </summary>
    public void Detach()
    {
        if (_context != null)
        {
            _context.Tiles.TilesChanged -= OnTilesChanged;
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
    /// <param name="configuration">Settings the pages are drawn with.</param>
    public void Update(Point hostScale, Vector snapOffset, PdfPanelConfiguration configuration)
    {
        if (_context == null)
        {
            return;
        }

        _configuration = configuration;
        _hostScale = hostScale;

        HashSet<int> visiblePageNumbers = [];

        if (_context.Frame != null)
        {
            foreach (PdfPanelFramePage framePage in _context.Frame.Pages)
            {
                int visiblePageNumber = framePage.Page.PageNumber;
                visiblePageNumbers.Add(visiblePageNumber);

                if (!_visuals.TryGetValue(visiblePageNumber, out WpfPageVisual? pageVisual))
                {
                    pageVisual = new WpfPageVisual(framePage);
                    _visuals.Add(visiblePageNumber, pageVisual);
                    Visual.Children.Add(pageVisual.Content);
                }

                pageVisual.FramePage = framePage;
                pageVisual.Content.Transform = CreatePageTransform(framePage.ContentToPanel, hostScale, snapOffset);

                UpdatePlaceholder(pageVisual);

                if (pageVisual.DrawnScale != _context.Scale
                    || pageVisual.DrawnHostScale != hostScale
                    || pageVisual.DrawnCornerRadius != _configuration.PageCornerRadius
                    || pageVisual.DrawnPlaceholderMode != _configuration.ThumbnailPlaceholderMode)
                {
                    _changedPageNumbers.Add(visiblePageNumber);
                }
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
            Visual.Children.Remove(hiddenVisual.Content);
            _visuals.Remove(pageNumber);
        }

        DrawChangedPages();
    }

    /// <summary>
    /// Requests the thumbnail of the page of <paramref name="pageVisual"/> as its placeholder while placeholders are
    /// drawn, unless the page is requested whole, and releases it when they are not.
    /// </summary>
    private void UpdatePlaceholder(WpfPageVisual pageVisual)
    {
        if (_context == null)
        {
            return;
        }

        if (_configuration.ThumbnailPlaceholderMode == PdfPanelThumbnailPlaceholderMode.None)
        {
            ReleasePlaceholder(pageVisual);
        }
        else if (pageVisual.PlaceholderRequest == null && !pageVisual.FramePage.IsRequestedWhole)
        {
            pageVisual.PlaceholderRequest = _context.Thumbnails.Request(pageVisual.FramePage.Page.PageNumber, PlaceholderTargetFactory);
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
        float cornerRadius = _configuration.PageCornerRadius;
        PdfPanelThumbnailPlaceholderMode placeholderMode = _configuration.ThumbnailPlaceholderMode;
        PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, framePage.Page.Size.Width, framePage.Page.Size.Height);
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

        pageVisual.DrawnScale = scale;
        pageVisual.DrawnHostScale = _hostScale;
        pageVisual.DrawnCornerRadius = cornerRadius;
        pageVisual.DrawnPlaceholderMode = placeholderMode;
    }

    /// <summary>
    /// Returns the drawing of the thumbnail of <paramref name="thumbnailSize"/> at the top-left corner of
    /// <paramref name="thumbnail"/> stretched over <paramref name="pageRect"/>, scaled linearly.
    /// </summary>
    private static DrawingGroup CreatePlaceholderDrawing(WpfPdfPanelRasterTarget thumbnail, in PdfIntegerSize thumbnailSize, Rect pageRect)
    {
        ImageBrush brush = new(thumbnail.Bitmap)
        {
            Viewbox = new Rect(0, 0, thumbnailSize.Width, thumbnailSize.Height),
            ViewboxUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill
        };

        DrawingGroup drawing = new();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.Linear);

        using (DrawingContext drawingContext = drawing.Open())
        {
            drawingContext.DrawRectangle(brush, null, pageRect);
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
