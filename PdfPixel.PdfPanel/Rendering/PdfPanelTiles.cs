using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.Snap;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;
using System.Threading;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Content tiles of the panel's pages, the only cache of them: which tiles each page needs at the current view, the
/// rasterized content of every tile received, rented from the document's memory pool, and the host's target it is shown
/// on, rented from its <see cref="IPdfPanelRasterTargetFactory"/>, both returned when the tile is released. A target shows the
/// tile's content with the page's dynamic annotations and user interface graphics drawn over it, drawn again in place
/// when they change. A tile of an earlier scale stays shown until it is out of view or the tiles of the current scale
/// over it are rasterized, and is released at that moment, so the next tile rasterized reuses its target.
/// </summary>
public sealed class PdfPanelTiles : IDisposable
{
    private static readonly PdfCancellationExecutionObserver DrawObserver = new(CancellationToken.None);

    private readonly PdfPanelContext _context;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelGraphics _graphics;
    private readonly IPdfPanelRasterTargetFactory _targetFactory;
    private readonly ILogger<PdfSnapSurface> _surfaceLogger;
    private readonly PdfSnapCache _snapCache = new();
    private readonly PdfSnapSurfaceParameters _surfaceParameters;
    private readonly Dictionary<int, PdfPageTiles> _pages = [];
    private readonly HashSet<int> _changedPageNumbers = [];

    internal PdfPanelTiles(PdfPanelContext context, PdfPanelGraphics graphics, IPdfPanelRasterTargetFactory targetFactory)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
        _targetFactory = targetFactory ?? throw new ArgumentNullException(nameof(targetFactory));
        _panelDocument = context.Document;
        _surfaceLogger = _panelDocument.Document.LoggerFactory.CreateLogger<PdfSnapSurface>();
        _surfaceParameters = new PdfSnapSurfaceParameters(PdfDeviceRgbColorSpaceConverter.Instance, _panelDocument.Document.MemoryPool, _snapCache);
        _panelDocument.TilesRasterized += OnTilesRasterized;
    }

    /// <summary>
    /// Raised on the UI thread when the tiles <see cref="GetTiles"/> returns for a page changed. A target whose pixels
    /// are drawn again in place raises nothing: the host shows them on <see cref="IPdfPanelRasterTarget.Unlock"/>.
    /// </summary>
    public event EventHandler<PdfPanelTilesChangedEventArgs>? TilesChanged;

    /// <summary>
    /// Returns the rasterized tiles of <paramref name="page"/> in drawing order: the tiles of earlier scales, then the
    /// tiles of the current scale over them, each destination snapped to whole panel pixels by the page's
    /// <see cref="PdfPanelFramePage.ContentToPanel"/>, so neighboring tiles share their edges at any scale.
    /// </summary>
    public IReadOnlyList<PdfPanelTile> GetTiles(in PdfPanelFramePage page)
    {
        List<PdfPanelTile> tiles = [];

        if (_pages.TryGetValue(page.PageNumber, out PdfPageTiles? pageTiles))
        {
            foreach (PdfPageTile tile in pageTiles.GetRasterizedTiles())
            {
                if (tile.Target != null)
                {
                    tiles.Add(new PdfPanelTile(tile.Target, PdfSnapGrid.SnapToWholeDevicePixels(tile.Destination, page.ContentToPanel)));
                }
            }
        }

        return tiles;
    }

    /// <summary>
    /// Brings the tiles of the visible regions of <paramref name="pages"/> to the tile grid of <paramref name="scale"/>
    /// and <paramref name="tileSize"/>, releases the tiles of the pages no longer among them and returns the request
    /// pages with the tiles each page still needs for its settings in <paramref name="pageSettings"/>, at the same
    /// index: the empty ones and the ones rasterized with other settings.
    /// </summary>
    internal ContentUpdatePage[] Update(RequestPageInfo[] pages, PdfPageTileSettings[] pageSettings, float scale, int tileSize)
    {
        HashSet<int> pageNumbers = [];
        var requestPages = new ContentUpdatePage[pages.Length];

        for (int pageIndex = 0; pageIndex < pages.Length; pageIndex++)
        {
            RequestPageInfo page = pages[pageIndex];
            PdfPageTileSettings settings = pageSettings[pageIndex];
            pageNumbers.Add(page.PageNumber);

            if (!_pages.TryGetValue(page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles = new PdfPageTiles();
                _pages.Add(page.PageNumber, pageTiles);
            }

            PdfIntegerRectangle grid = PdfPageContentTiler.GetTileGrid(page.Page, page.VisibleRegion, scale, tileSize);
            PdfIntegerRectangle pagePixels = PdfPageContentTiler.GetPagePixels(page.Page, scale);
            ReleaseTiles(page.PageNumber, pageTiles.Update(scale, tileSize, grid, pagePixels, page.VisibleRegion, page.Rotation, settings));

            List<PdfIntegerPoint> gridPoints = [];

            foreach (PdfPageTile tile in pageTiles.GetGridTiles())
            {
                if (tile.IsOutOfDate(settings, page.Page))
                {
                    gridPoints.Add(tile.GridPoint);
                }
            }

            requestPages[pageIndex] = new ContentUpdatePage(page.Page, page.Rotation, settings, gridPoints);
        }

        List<int> removedPageNumbers = [];

        foreach (int pageNumber in _pages.Keys)
        {
            if (!pageNumbers.Contains(pageNumber))
            {
                removedPageNumbers.Add(pageNumber);
            }
        }

        foreach (int pageNumber in removedPageNumbers)
        {
            RemovePage(pageNumber);
        }

        RaiseTilesChanged();

        return requestPages;
    }

    /// <summary>
    /// Draws again the targets of <paramref name="pages"/> whose page's dynamic annotations changed state, those under
    /// the annotations that changed, and every target of the pages of <paramref name="updatedPageNumbers"/>, whose
    /// user interface graphics changed.
    /// </summary>
    internal void Draw(RequestPageInfo[] pages, IReadOnlyList<int> updatedPageNumbers)
    {
        foreach (RequestPageInfo page in pages)
        {
            if (!_pages.TryGetValue(page.PageNumber, out PdfPageTiles? pageTiles))
            {
                continue;
            }

            PdfAnnotationStates? previousStates = pageTiles.DynamicStates;
            PdfAnnotationStates? states = CreateDynamicStates(page.Page, pageTiles);
            pageTiles.DynamicStates = states;

            if (ContainsPage(updatedPageNumbers, page.PageNumber) || (previousStates == null) != (states == null))
            {
                DrawTiles(page.Page, pageTiles, regions: null);
            }
            else if (previousStates != null && states != null && previousStates != states)
            {
                DrawTiles(page.Page, pageTiles, page.Page.GetChangedAnnotationRegions(previousStates, states));
            }
        }
    }

    /// <summary>
    /// Draws again every target of the pages of <paramref name="pageNumbers"/>, whose user interface graphics changed.
    /// </summary>
    internal void Draw(IReadOnlyList<int> pageNumbers)
    {
        foreach (int pageNumber in pageNumbers)
        {
            if (_pages.TryGetValue(pageNumber, out PdfPageTiles? pageTiles))
            {
                DrawTiles(_panelDocument.Pages[pageNumber - 1], pageTiles, regions: null);
            }
        }
    }

    /// <summary>
    /// Returns whether a tile at the grid points of <paramref name="page"/> is not asked for by a request yet.
    /// </summary>
    internal bool HasUnrequestedTiles(ContentUpdatePage page)
    {
        return _pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles)
            && pageTiles.HasUnrequestedTiles(page.GridPoints);
    }

    /// <summary>
    /// Records that a request asks for the tiles at the grid points of <paramref name="pages"/>.
    /// </summary>
    internal void SetRequested(ContentUpdatePage[] pages)
    {
        foreach (ContentUpdatePage page in pages)
        {
            if (_pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles.SetRequested(page.GridPoints);
            }
        }
    }

    /// <summary>
    /// Releases the tiles of every page.
    /// </summary>
    internal void Clear()
    {
        List<int> pageNumbers = [.. _pages.Keys];

        foreach (int pageNumber in pageNumbers)
        {
            RemovePage(pageNumber);
        }

        RaiseTilesChanged();
    }

    private void RemovePage(int pageNumber)
    {
        PdfPageTiles pageTiles = _pages[pageNumber];
        _pages.Remove(pageNumber);

        ReleaseTiles(pageNumber, pageTiles.RemoveAll());
    }

    /// <summary>
    /// Returns the targets and content of <paramref name="tiles"/>, which belong to the page of
    /// <paramref name="pageNumber"/> and are no longer held, to their pools.
    /// </summary>
    private void ReleaseTiles(int pageNumber, List<PdfPageTile> tiles)
    {
        if (tiles.Count == 0)
        {
            return;
        }

        ReturnTiles(tiles);
        _changedPageNumbers.Add(pageNumber);
    }

    private void ReturnTiles(List<PdfPageTile> tiles)
    {
        foreach (PdfPageTile tile in tiles)
        {
            if (tile.Target != null)
            {
                _targetFactory.Release(tile.Target);
            }

            if (tile.Content != null)
            {
                tile.Content.Value.Dispose();
            }
        }
    }

    private void RaiseTilesChanged()
    {
        if (_changedPageNumbers.Count == 0)
        {
            return;
        }

        int[] pageNumbers = [.. _changedPageNumbers];
        _changedPageNumbers.Clear();

        foreach (int pageNumber in pageNumbers)
        {
            TilesChanged?.Invoke(this, new PdfPanelTilesChangedEventArgs(pageNumber));
        }
    }

    /// <summary>
    /// Keeps the content of <paramref name="tiles"/>, rasterized together for one page at one scale and tile size, for
    /// the tiles their page still holds at their grid points, draws their targets, renting the target and the content
    /// for an empty tile, releases the tiles of earlier scales they replace and raises <see cref="TilesChanged"/> once
    /// for the page when its tiles changed. Skips the tiles rasterized with settings out of date for the page's current
    /// ones, from a request a later one replaced.
    /// </summary>
    private void OnTilesRasterized(PdfPageRasterizedTiles tiles)
    {
        if (!_pages.TryGetValue(tiles.PageNumber, out PdfPageTiles? pageTiles) || pageTiles.Settings == null)
        {
            return;
        }

        PdfPanelPage page = _panelDocument.Pages[tiles.PageNumber - 1];
        PdfAnnotationStates? previousStates = pageTiles.DynamicStates;
        pageTiles.DynamicStates = CreateDynamicStates(page, pageTiles);

        foreach (PdfPageRasterizedTile tile in tiles.Tiles)
        {
            KeepTile(tiles, tile, page, pageTiles, pageTiles.Settings);
        }

        if (previousStates != pageTiles.DynamicStates)
        {
            DrawTiles(page, pageTiles, regions: null);
        }

        ReleaseTiles(tiles.PageNumber, pageTiles.RemoveReplacedTiles());
        RaiseTilesChanged();
    }

    /// <summary>
    /// Keeps the content of <paramref name="tile"/>, one of <paramref name="tiles"/>, for the tile
    /// <paramref name="pageTiles"/> still holds at its grid point and draws its target, renting the target and the
    /// content for an empty tile; skips it when it is out of date for <paramref name="pageSettings"/>, the page's current
    /// settings.
    /// </summary>
    private void KeepTile(PdfPageRasterizedTiles tiles, PdfPageRasterizedTile tile, PdfPanelPage page, PdfPageTiles pageTiles, PdfPageTileSettings pageSettings)
    {
        PdfPageTile? pageTile = pageTiles.FindTile(tiles.Scale, tiles.TileSize, tile.GridPoint);

        if (pageTile != null && !tiles.Settings.IsOutOfDate(pageTile.Destination, pageSettings, page))
        {
            IPdfPanelRasterTarget? rasterTarget = pageTile.Target;
            PdfMemoryBlock? content = pageTile.Content;

            if (rasterTarget == null)
            {
                rasterTarget = _targetFactory.Rent(pageTile.Pixels.Width, pageTile.Pixels.Height);
            }

            if (content == null)
            {
                content = _panelDocument.Document.MemoryPool.Rent(tile.Samples.RowBytes * tile.Samples.Height, (int)PdfPanelMemoryCategory.TileContent);
            }

            CopyRows(tile.Samples, content.Value);
            pageTile.SetRasterized(rasterTarget, content.Value, tiles.Settings);
            DrawTile(page, pageTiles, pageTile);
            _changedPageNumbers.Add(tiles.PageNumber);
        }
    }

    private PdfAnnotationStates? CreateDynamicStates(PdfPanelPage page, PdfPageTiles pageTiles)
        => _context.Annotations.CreateDynamicStates(page, pageTiles.Rotation, pageTiles.Scale, _context.ReferenceScale);

    private static void CopyRows(PdfImageSamples samples, in PdfMemoryBlock content)
    {
        int rowBytes = samples.RowBytes;
        Span<byte> contentBytes = content.Span;

        for (int row = 0; row < samples.Height; row++)
        {
            samples.GetRow(row).Slice(0, rowBytes).CopyTo(contentBytes.Slice(row * rowBytes, rowBytes));
        }
    }

    /// <summary>
    /// Draws again the targets of the rasterized tiles of the current grid of <paramref name="pageTiles"/> that overlap
    /// <paramref name="regions"/>, in content coordinates, or all of them without regions.
    /// </summary>
    private void DrawTiles(PdfPanelPage page, PdfPageTiles pageTiles, PdfRectangle[]? regions)
    {
        foreach (PdfPageTile tile in pageTiles.GetGridTiles())
        {
            if (regions == null || Overlaps(tile.Destination, regions))
            {
                DrawTile(page, pageTiles, tile);
            }
        }
    }

    /// <summary>
    /// Draws the target of <paramref name="tile"/>: its content, the page's dynamic annotations and its user interface
    /// graphics over it. Leaves a tile that is not rasterized for the page's current grid and settings as it is.
    /// </summary>
    private void DrawTile(PdfPanelPage page, PdfPageTiles pageTiles, PdfPageTile tile)
    {
        IPdfPanelRasterTarget? target = tile.Target;
        PdfMemoryBlock? content = tile.Content;
        PdfPageTileSettings? settings = tile.Settings;
        PdfPageTileSettings? pageSettings = pageTiles.Settings;

        if (target == null
            || content == null
            || settings == null
            || pageSettings == null
            || !tile.IsOnGrid(pageTiles.Scale, pageTiles.TileSize)
            || settings.IsOutOfDate(tile.Destination, pageSettings, page))
        {
            return;
        }

        PdfCommandRecorder? graphics = _graphics.GetRecording(page.PageNumber);
        PdfCommandRecorder? annotations = null;

        if (pageTiles.DynamicStates != null)
        {
            using LockedContent<PdfCommandRecorder> lockedAnnotations = page.CacheEntry.AnnotationContent.ContentCommandRecording.GetContent();
            annotations = lockedAnnotations.Content;
        }

        Memory<byte> pixels = target.Lock();

        try
        {
            content.Value.Span.CopyTo(pixels.Span);

            if (annotations != null || graphics != null)
            {
                PdfImageSamples samples = PdfPageRasterExtensions.CreateRasterSamples(pixels, tile.Pixels.Width, tile.Pixels.Height, _context.Renderer.TileChannelOrder);
                PdfCommandExecutionContext executionContext = PdfPageContentTiler.CreateExecutionContext(
                    page,
                    settings,
                    pageTiles.DynamicStates,
                    _context.Renderer.CreateImageCacheParameters(),
                    new PdfRectangle(0, 0, tile.Pixels.Width, tile.Pixels.Height),
                    DrawObserver);

                using PdfSnapSurface surface = new(samples, _surfaceParameters, executionContext, _surfaceLogger);
                PdfPageContentTiler.TransformToTile(surface, tile.Pixels, tile.Scale);

                if (annotations != null)
                {
                    // TODO: [MEDIUM] inspect the annotation recording once and draw it without the document locker when it holds
                    // nothing that reads the document (images, text, shadings with lazily read data): almost always it is
                    // plain graphics
                    lock (_panelDocument.DocumentLocker)
                    {
                        surface.Save();
                        surface.Concat(page.PdfToPageMatrix);
                        surface.Process(new DrawGroupCommand(annotations));
                        surface.Restore();
                    }
                }

                if (graphics != null)
                {
                    surface.Process(new DrawGroupCommand(graphics));
                }
            }
        }
        finally
        {
            target.Unlock();
        }
    }

    private static bool Overlaps(in PdfRectangle destination, PdfRectangle[] regions)
    {
        foreach (PdfRectangle region in regions)
        {
            PdfRectangle overlap = PdfRectangle.Intersect(destination, region);

            if (overlap.Width > 0 && overlap.Height > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsPage(IReadOnlyList<int> pageNumbers, int pageNumber)
    {
        foreach (int number in pageNumbers)
        {
            if (number == pageNumber)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _panelDocument.TilesRasterized -= OnTilesRasterized;

        foreach (PdfPageTiles pageTiles in _pages.Values)
        {
            ReturnTiles(pageTiles.RemoveAll());
        }

        _pages.Clear();
        _snapCache.Clear();
    }
}
