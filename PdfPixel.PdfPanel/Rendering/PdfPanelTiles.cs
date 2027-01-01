using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Scheduling;
using PdfPixel.Snap;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Content tiles of the panel's pages, the only cache of them: which tiles each page needs at the current view, the
/// rasterized content of every tile received, rented from the document's memory pool and returned when the tile is
/// released, and the host's targets of the tiles in view, rented from its <see cref="IPdfPanelRasterTargetFactory"/>
/// and returned when a tile leaves the view. A target shows the tile's content with the page's dynamic annotations and
/// user interface graphics drawn over it, drawn again in place when they change. A tile of an earlier scale stays shown
/// until it is out of view or the tiles of the current scale over it are shown.
/// </summary>
public sealed class PdfPanelTiles : IDisposable
{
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
    /// Returns the tiles of <paramref name="page"/> to show in drawing order: the tiles of earlier scales, then the
    /// tiles of the current scale over them, each destination snapped to whole panel pixels by the page's
    /// <see cref="PdfPanelFramePage.ContentToPanel"/>, so neighboring tiles share their edges at any scale.
    /// </summary>
    public IReadOnlyList<PdfPanelTile> GetTiles(in PdfPanelFramePage page)
    {
        List<PdfPanelTile> tiles = [];

        if (_pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles))
        {
            foreach (PdfPageTile tile in pageTiles.GetShownTiles())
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
    /// Brings the tiles of the requested regions of the pages of the panel's frame to the tile grid of its scale and the
    /// requested tile size, releases the tiles of the pages no longer among them and returns the request pages with the
    /// tiles each page still needs for its settings in <paramref name="pageSettings"/>, at the same index: the empty ones
    /// and the ones rasterized with other settings, except those a request sent asks for.
    /// </summary>
    internal ContentUpdatePage[] Update(PdfPageTileSettings[] pageSettings)
    {
        PdfPanelFrame? frame = _context.Frame;

        if (frame == null)
        {
            return Array.Empty<ContentUpdatePage>();
        }

        int tileSize = _context.TileRequests.TileSize;
        HashSet<int> pageNumbers = [];
        var requestPages = new ContentUpdatePage[frame.Pages.Count];

        for (int pageIndex = 0; pageIndex < requestPages.Length; pageIndex++)
        {
            PdfPanelFramePage page = frame.Pages[pageIndex];
            int visiblePageNumber = page.Page.PageNumber;
            PdfPageTileSettings settings = pageSettings[pageIndex];
            pageNumbers.Add(visiblePageNumber);

            if (!_pages.TryGetValue(visiblePageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles = new PdfPageTiles(page.Page, _panelDocument.ObserverFactory);
                _pages.Add(visiblePageNumber, pageTiles);
            }

            ReleaseTiles(visiblePageNumber, pageTiles.Update(page, settings, tileSize));

            requestPages[pageIndex] = new ContentUpdatePage(page.Page, frame.Scale, frame.ReferenceScale, page.Rotation, settings, pageTiles.GetTilesToRequest());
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

        return requestPages;
    }

    /// <summary>
    /// Draws again the targets under the user interface graphics that changed and under the dynamic annotations that changed
    /// state, brings the targets of every page to its tiles in view and raises
    /// <see cref="TilesChanged"/> for each page whose tiles to show changed since the last time.
    /// </summary>
    internal void Draw()
    {
        foreach (KeyValuePair<int, PdfPageTiles> pageEntry in _pages)
        {
            PdfPanelPage page = _panelDocument.Pages[pageEntry.Key - 1];
            PdfPageTiles pageTiles = pageEntry.Value;
            PdfAnnotationStates? previousStates = pageTiles.DynamicStates;
            PdfAnnotationStates? states = CreateDynamicStates(page, pageTiles);
            pageTiles.DynamicStates = states;

            DrawTiles(page, pageTiles, GetChangedRegions(page, previousStates, states));
            UpdateTargets(page, pageTiles);
        }

        RaiseTilesChanged();
    }

    /// <summary>
    /// Returns whether a tile of <paramref name="page"/> is not asked for by a request yet.
    /// </summary>
    internal bool HasUnrequestedTiles(ContentUpdatePage page)
    {
        return _pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles)
            && pageTiles.HasUnrequestedTiles(page);
    }

    /// <summary>
    /// Records that the next request sent asks for the tiles of <paramref name="pages"/>.
    /// </summary>
    internal void SetRequested(ContentUpdatePage[] pages)
    {
        foreach (ContentUpdatePage page in pages)
        {
            if (_pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles.SetRequested(page);
            }
        }
    }

    /// <summary>
    /// Records that the request asking for the tiles of <paramref name="pages"/> was sent.
    /// </summary>
    internal void SetSent(ContentUpdatePage[] pages)
    {
        foreach (ContentUpdatePage page in pages)
        {
            if (_pages.TryGetValue(page.Page.PageNumber, out PdfPageTiles? pageTiles))
            {
                pageTiles.SetSent(page);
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
    /// Returns the targets of <paramref name="tiles"/>, which belong to the page of <paramref name="pageNumber"/> and are
    /// no longer held, to their factory.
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
    /// the tiles their page still holds at their grid points, brings the targets of the page to its tiles in view and
    /// raises <see cref="TilesChanged"/> once for the page when its tiles to show changed. Disposes the tiles it does not
    /// keep, such as those rasterized with settings out of date for the page's current ones.
    /// </summary>
    private void OnTilesRasterized(PdfPageRasterizedTiles tiles)
    {
        if (!_pages.TryGetValue(tiles.PageNumber, out PdfPageTiles? pageTiles) || pageTiles.Settings == null)
        {
            foreach (PdfPageRasterizedTile tile in tiles.Tiles)
            {
                tile.Dispose();
            }

            return;
        }

        pageTiles.EndRequest(tiles);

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

        UpdateTargets(page, pageTiles);
        RaiseTilesChanged();
    }

    /// <summary>
    /// Releases the targets of the tiles of <paramref name="pageTiles"/> that left the view, rents and draws one for each
    /// tile in view that has none and is up to date, and releases the tiles of earlier scales these replace.
    /// </summary>
    private void UpdateTargets(PdfPanelPage page, PdfPageTiles pageTiles)
    {
        PdfPageTileSettings? settings = pageTiles.Settings;

        if (settings == null)
        {
            return;
        }

        foreach (PdfPageTile tile in pageTiles.GetGridTiles())
        {
            bool isVisible = pageTiles.IsVisible(tile);

            if (!isVisible && tile.Target != null)
            {
                _targetFactory.Release(tile.Target);
                tile.Target = null;
                _changedPageNumbers.Add(page.PageNumber);
            }
            else if (isVisible && tile.Target == null && !tile.IsOutOfDate(settings, page))
            {
                tile.Target = _targetFactory.Rent(tile.Pixels.Width, tile.Pixels.Height);
                DrawTile(page, pageTiles, tile);
                _changedPageNumbers.Add(page.PageNumber);
            }
        }

        ReleaseTiles(page.PageNumber, pageTiles.RemoveReplacedTiles());
    }

    /// <summary>
    /// Keeps <paramref name="tile"/>, one of <paramref name="tiles"/>, as the content of the tile
    /// <paramref name="pageTiles"/> still holds at its grid point and draws that tile's target when it has one; disposes
    /// it when there is no such tile or it is out of date for <paramref name="pageSettings"/>, the page's current
    /// settings.
    /// </summary>
    private void KeepTile(PdfPageRasterizedTiles tiles, PdfPageRasterizedTile tile, PdfPanelPage page, PdfPageTiles pageTiles, PdfPageTileSettings pageSettings)
    {
        PdfPageTile? pageTile = pageTiles.FindTile(tiles.Scale, tiles.TileSize, tile.RequestTile.GridPoint);

        if (pageTile != null && !tiles.Settings.IsOutOfDate(pageTile.Destination, pageSettings, page))
        {
            pageTile.SetRasterized(tile, tiles.Settings);
            DrawTile(page, pageTiles, pageTile);
        }
        else
        {
            tile.Dispose();
        }
    }

    /// <summary>
    /// Returns the states the dynamic annotations of <paramref name="page"/> are drawn in over its tiles, or
    /// <see langword="null"/> while they are not loaded or when the page has none.
    /// </summary>
    private PdfAnnotationStates? CreateDynamicStates(PdfPanelPage page, PdfPageTiles pageTiles)
    {
        if (!page.CacheEntry.HasDynamicAnnotations)
        {
            return null;
        }

        return page.CreateAnnotationStates(PdfPanelAnnotationKind.Dynamic, pageTiles.Scale, _context.ReferenceScale, pageTiles.Rotation);
    }

    /// <summary>
    /// Returns the regions of <paramref name="page"/> where its user interface graphics or its dynamic annotations changed,
    /// in content coordinates, or <see langword="null"/> for the whole page.
    /// </summary>
    private PdfRectangle[]? GetChangedRegions(PdfPanelPage page, PdfAnnotationStates? previousStates, PdfAnnotationStates? states)
    {
        if ((previousStates == null) != (states == null))
        {
            return null;
        }

        List<PdfRectangle> regions = [];

        if (_graphics.IsUpdated(page.PageNumber))
        {
            PdfRectangle[]? updatedAreas = _graphics.GetUpdatedAreas(page.PageNumber);

            if (updatedAreas == null)
            {
                return null;
            }

            regions.AddRange(updatedAreas);
        }

        if (previousStates != null && states != null && previousStates != states)
        {
            regions.AddRange(page.GetChangedAnnotationRegions(previousStates, states));
        }

        return regions.ToArray();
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
                PdfImageSamples samples = PdfPageRasterExtensions.CreateRasterSamples(pixels, tile.Pixels.Width, tile.Pixels.Height, _context.TileRequests.TileChannelOrder);
                PdfCommandExecutionContext executionContext = PdfPageContentTiler.CreateExecutionContext(
                    page,
                    settings,
                    pageTiles.DynamicStates,
                    _context.TileRequests.CreateImageCacheParameters(),
                    new PdfRectangle(0, 0, tile.Pixels.Width, tile.Pixels.Height),
                    tile.Observer);

                using PdfSnapSurface surface = new(samples, _surfaceParameters, executionContext, _surfaceLogger);
                PdfPageContentTiler.TransformToTile(surface, tile.Pixels, tile.Scale);

                if (pageTiles.DynamicStates != null)
                {
                    // The graphics of an edited form field, a dynamic annotation, use the fonts of the document.
                    lock (_panelDocument.DocumentLocker)
                    {
                        DrawOverContent(surface, page, annotations, graphics);
                    }
                }
                else
                {
                    DrawOverContent(surface, page, annotations, graphics);
                }
            }
        }
        finally
        {
            target.Unlock();
        }
    }

    private static void DrawOverContent(PdfSnapSurface surface, PdfPanelPage page, PdfCommandRecorder? annotations, PdfCommandRecorder? graphics)
    {
        if (annotations != null)
        {
            surface.Process(SaveStateCommand.Instance);
            surface.Process(new ConcatMatrixCommand(page.PdfToPageMatrix));
            surface.Process(new DrawGroupCommand(annotations));
            surface.Process(RestoreStateCommand.Instance);
        }

        if (graphics != null)
        {
            surface.Process(new DrawGroupCommand(graphics));
        }
    }

    private static bool Overlaps(in PdfRectangle destination, PdfRectangle[] regions)
    {
        foreach (PdfRectangle region in regions)
        {
            PdfRectangle overlap = PdfRectangle.Intersect(destination, region);

            if (overlap.HasArea)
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
