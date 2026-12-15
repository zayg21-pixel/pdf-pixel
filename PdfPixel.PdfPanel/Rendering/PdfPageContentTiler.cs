using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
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
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Rasterizes page content and annotation commands with Snap into the tiles a content request asks for.
/// </summary>
internal sealed class PdfPageContentTiler : IDisposable
{
    private readonly object _locker = new();
    private readonly PdfMemoryPool _memoryPool;
    private readonly PdfMemoryBlock _tileBlock;
    private readonly PdfImageSamples _tileSamples;
    private readonly PdfSnapSurface _surface;
    private bool _rasterizing;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PdfPageContentTiler"/> class.
    /// </summary>
    /// <param name="panelDocument">Document whose pages are tiled.</param>
    /// <param name="tileSize">Edge length of a tile in device pixels.</param>
    /// <param name="channelOrder">Order of the channels of the tiles' pixels.</param>
    /// <param name="surfaceParameters">Parameters of the Snap surface the tiles are rasterized on.</param>
    public PdfPageContentTiler(PdfPanelDocument panelDocument, int tileSize, PdfPanelTileChannelOrder channelOrder, PdfSnapSurfaceParameters surfaceParameters)
    {
        if (panelDocument == null)
        {
            throw new ArgumentNullException(nameof(panelDocument));
        }

        TileSize = tileSize;
        ChannelOrder = channelOrder;

        _memoryPool = panelDocument.Document.MemoryPool;

        PdfCommandExecutionContext initialContext = new(
            new PdfCommandExecutionParameters(),
            panelDocument.Document.OptionalContentProperties.GetDefaultStates(),
            PdfAnnotationStates.Empty,
            new PdfCancellationExecutionObserver(CancellationToken.None));

        _tileBlock = _memoryPool.Rent(tileSize * tileSize * PdfPageRasterExtensions.RasterBytesPerPixel, (int)PdfPanelMemoryCategory.Surfaces);
        _tileSamples = PdfPageRasterExtensions.CreateRasterSamples(_tileBlock.Memory, tileSize, tileSize, channelOrder);
        _surface = new PdfSnapSurface(_tileSamples, surfaceParameters, initialContext, panelDocument.Document.LoggerFactory.CreateLogger<PdfSnapSurface>());
    }

    /// <summary>
    /// Edge length of a single tile in device pixels.
    /// </summary>
    public int TileSize { get; }

    /// <summary>
    /// Gets the order of the channels of the tiles' pixels.
    /// </summary>
    public PdfPanelTileChannelOrder ChannelOrder { get; }

    /// <summary>
    /// Rasterizes the tiles at the grid points of <paramref name="page"/> from the content and annotation recordings
    /// of its cache entry, the annotations drawn over the page group, until <paramref name="observer"/>
    /// is cancelled, and hands the tiles rasterized to <paramref name="onTilesRasterized"/> at once, which owns them
    /// from then on.
    /// </summary>
    /// <param name="page">The page of the request the tiles are rasterized for.</param>
    /// <param name="request">The request the tiles are rasterized for.</param>
    /// <param name="settings">The settings the tiles are rasterized with.</param>
    /// <param name="observer">The observer that cancels the rasterization.</param>
    /// <param name="onTilesRasterized">Receives the tiles rasterized, when there are any.</param>
    public async ValueTask UpdateTilesAsync(
        ContentUpdatePage page,
        ContentUpdateRequest request,
        PdfPageTileSettings settings,
        IPdfCancellableExecutionObserver observer,
        Action<IReadOnlyList<PdfPageRasterizedTile>> onTilesRasterized)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (settings == null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        if (onTilesRasterized == null)
        {
            throw new ArgumentNullException(nameof(onTilesRasterized));
        }

        if (page.GridPoints.Count == 0)
        {
            return;
        }

        PdfPageCacheEntry cacheEntry = page.Page.CacheEntry;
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

        lock (_locker)
        {
            if (_disposed)
            {
                return;
            }

            _rasterizing = true;
        }

        List<PdfPageRasterizedTile> rasterizedTiles = [];

        try
        {
            DrawGroupCommand pageGroup = CreatePageGroup(page.Page, content);

            await RasterizeTilesAsync(pageGroup, annotations, page, request, settings, observer, rasterizedTiles).ConfigureAwait(false);
        }
        finally
        {
            lock (page.Page.PanelDocument.DocumentLocker)
            {
                page.Page.PanelDocument.Document.ImageCache.Tiles.Trim(request.ImageTileCacheCapacity);
            }

            if (rasterizedTiles.Count > 0)
            {
                onTilesRasterized(rasterizedTiles);
            }

            lock (page.Page.PanelDocument.DocumentLocker)
            {
                lock (_locker)
                {
                    _rasterizing = false;

                    if (_disposed)
                    {
                        _surface.Dispose();
                        _tileBlock.Dispose();
                    }
                }
            }
        }
    }

    /// <summary>
    /// Expands <paramref name="region"/> outward to the boundaries of the tile grid.
    /// </summary>
    /// <param name="region">Region in content coordinates.</param>
    /// <param name="scale">Rendering scale the tiles are rasterized at.</param>
    /// <param name="tileSize">Edge length of a single tile in device pixels.</param>
    public static PdfRectangle SnapToTileGrid(in PdfRectangle region, float scale, int tileSize)
    {
        float tileContentSize = tileSize / scale;

        return new PdfRectangle(
            MathF.Floor(region.Left / tileContentSize) * tileContentSize,
            MathF.Floor(region.Top / tileContentSize) * tileContentSize,
            MathF.Ceiling(region.Right / tileContentSize) * tileContentSize,
            MathF.Ceiling(region.Bottom / tileContentSize) * tileContentSize);
    }

    /// <summary>
    /// Returns the columns and rows of the tile grid of <paramref name="scale"/> and <paramref name="tileSize"/> whose
    /// tiles <paramref name="region"/> of <paramref name="page"/> reaches within the page bounds.
    /// </summary>
    public static PdfIntegerRectangle GetTileGrid(PdfPanelPage page, in PdfRectangle region, float scale, int tileSize)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        PdfIntegerRectangle pagePixels = GetPagePixels(page, scale);
        PdfIntegerRectangle regionPixels = PdfIntegerRectangle.Intersect(ToPixels(region, scale), pagePixels);

        if (regionPixels.Width <= 0 || regionPixels.Height <= 0)
        {
            return PdfIntegerRectangle.Empty;
        }
        else
        {
            return new PdfIntegerRectangle(
                regionPixels.Left / tileSize,
                regionPixels.Top / tileSize,
                (regionPixels.Right + tileSize - 1) / tileSize,
                (regionPixels.Bottom + tileSize - 1) / tileSize);
        }
    }

    /// <summary>
    /// Returns the command that draws <paramref name="content"/> as the page group of <paramref name="page"/>.
    /// </summary>
    private static DrawGroupCommand CreatePageGroup(PdfPanelPage page, PdfCommandRecorder content)
    {
        lock (page.PanelDocument.DocumentLocker)
        {
            return page.PdfPage.CreatePageGroup(content);
        }
    }

    /// <summary>
    /// Rasterizes the tiles at the grid points of <paramref name="page"/>, in their order, into
    /// <paramref name="rasterizedTiles"/>, until <paramref name="observer"/> is cancelled.
    /// </summary>
    private async ValueTask RasterizeTilesAsync(
        DrawGroupCommand pageGroup,
        PdfCommandRecorder? annotations,
        ContentUpdatePage page,
        ContentUpdateRequest request,
        PdfPageTileSettings settings,
        IPdfCancellableExecutionObserver observer,
        List<PdfPageRasterizedTile> rasterizedTiles)
    {
        PdfIntegerRectangle pagePixels = GetPagePixels(page.Page, request.Scale);
        PdfIntegerRectangle passPixels = PdfIntegerRectangle.Intersect(GetPassPixels(page.GridPoints), pagePixels);

        foreach (PdfIntegerPoint gridPoint in page.GridPoints)
        {
            if (observer.IsCancelled)
            {
                return;
            }

            PdfIntegerRectangle tilePixels = GetTilePixels(gridPoint, TileSize);
            PdfRectangle visibleRegion = new(
                passPixels.Left - tilePixels.Left,
                passPixels.Top - tilePixels.Top,
                passPixels.Right - tilePixels.Left,
                passPixels.Bottom - tilePixels.Top);
            PdfCommandExecutionContext executionContext = CreateExecutionContext(page.Page, settings, settings.AnnotationStates, visibleRegion, observer);

            try
            {
                lock (page.Page.PanelDocument.DocumentLocker)
                {
                    RasterizeTile(executionContext, page.Page.PdfPage, pageGroup, annotations, request.Scale, tilePixels, pagePixels);
                }

                if (!observer.IsCancelled)
                {
                    PdfPageRaster raster;

                    lock (page.Page.PanelDocument.DocumentLocker)
                    {
                        raster = PdfPageRaster.Rent(_memoryPool, TileSize, TileSize, ChannelOrder, PdfPanelMemoryCategory.Tiles);
                    }

                    _tileSamples.CopyRegion(new PdfIntegerRectangle(0, 0, TileSize, TileSize), raster.Samples);
                    rasterizedTiles.Add(new PdfPageRasterizedTile(
                        page.Page.PageNumber,
                        request.Scale,
                        gridPoint,
                        settings,
                        raster));
                }

                await observer.YieldAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Returns the device pixels the tiles at <paramref name="gridPoints"/> span together, from the top-left corner
    /// of the first column and row to the bottom-right corner of the last.
    /// </summary>
    private PdfIntegerRectangle GetPassPixels(IReadOnlyList<PdfIntegerPoint> gridPoints)
    {
        int left = int.MaxValue;
        int top = int.MaxValue;
        int right = int.MinValue;
        int bottom = int.MinValue;

        foreach (PdfIntegerPoint gridPoint in gridPoints)
        {
            left = Math.Min(left, gridPoint.X);
            top = Math.Min(top, gridPoint.Y);
            right = Math.Max(right, gridPoint.X + 1);
            bottom = Math.Max(bottom, gridPoint.Y + 1);
        }

        return new PdfIntegerRectangle(left * TileSize, top * TileSize, right * TileSize, bottom * TileSize);
    }

    /// <summary>
    /// Creates the execution context a tile of <paramref name="page"/> is drawn with in <paramref name="settings"/>, its
    /// visible region <paramref name="visibleRegion"/> in the device space of the tile; annotations are drawn in
    /// <paramref name="annotationStates"/>, or in their default state without them.
    /// </summary>
    public static PdfCommandExecutionContext CreateExecutionContext(
        PdfPanelPage page,
        PdfPageTileSettings settings,
        PdfAnnotationStates? annotationStates,
        in PdfRectangle visibleRegion,
        IPdfExecutionObserver observer)
    {
        PdfImageCacheParameters imageCacheParameters = new() { Mode = PdfImageCacheMode.Manual };
        PdfCommandExecutionParameters executionParameters = new()
        {
            Antialias = settings.Antialias,
            DeviceColorMapping = page.PdfPage.DeviceColorMapping,
            ImageCacheParameters = imageCacheParameters
        };
        PdfAnnotationStates drawnStates = PdfAnnotationStates.Empty;

        if (annotationStates != null)
        {
            drawnStates = annotationStates;
        }

        return new PdfCommandExecutionContext(
            executionParameters,
            settings.OptionalContentStates,
            drawnStates,
            observer,
            visibleRegion);
    }

    /// <summary>
    /// Places the content space of a page at <paramref name="scale"/> on <paramref name="surface"/>, which holds the tile
    /// at <paramref name="tilePixels"/>, clipped to the part of the page pixels <paramref name="pagePixels"/> the tile
    /// covers.
    /// </summary>
    public static void TransformToTile(PdfSnapSurface surface, in PdfIntegerRectangle tilePixels, in PdfIntegerRectangle pagePixels, float scale)
    {
        PdfIntegerRectangle coveredPixels = PdfIntegerRectangle.Intersect(tilePixels, pagePixels);
        PdfPathBuilder coveredArea = new();
        coveredArea.AddRect(new PdfRectangle(coveredPixels.Left, coveredPixels.Top, coveredPixels.Right, coveredPixels.Bottom));

        surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(-tilePixels.Left, -tilePixels.Top)));
        surface.Process(new DrawPathCommand(coveredArea.ToPath(), new PdfPaint(PdfPaintStyle.Clip)));
        surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateScale(scale, scale)));
    }

    /// <summary>
    /// Returns the pixels of the tile at <paramref name="gridPoint"/> of a grid of tiles of <paramref name="tileSize"/>
    /// pixels.
    /// </summary>
    public static PdfIntegerRectangle GetTilePixels(in PdfIntegerPoint gridPoint, int tileSize)
    {
        return new(
            gridPoint.X * tileSize,
            gridPoint.Y * tileSize,
            (gridPoint.X + 1) * tileSize,
            (gridPoint.Y + 1) * tileSize);
    }

    /// <summary>
    /// Returns the pixels of <paramref name="page"/> at <paramref name="scale"/> that the panel draws: its origin lies on
    /// a whole panel pixel, and its far edges are snapped to the nearest whole pixel, at least one pixel from it.
    /// </summary>
    public static PdfIntegerRectangle GetPagePixels(PdfPanelPage page, float scale)
    {
        return new(
            0,
            0,
            (int)Math.Max(1f, PdfSnapGrid.SnapToWholePixel(page.Size.Width * scale)),
            (int)Math.Max(1f, PdfSnapGrid.SnapToWholePixel(page.Size.Height * scale)));
    }

    /// <summary>
    /// Rasterizes the tile at <paramref name="tilePixels"/> on the tile surface cleared to paper: the page group and the
    /// static annotations over it, placed by the page transformations of <paramref name="pdfPage"/>, clipped to the part
    /// of the page the tile covers. Called under the document locker.
    /// </summary>
    private void RasterizeTile(
        PdfCommandExecutionContext executionContext,
        IPdfPage pdfPage,
        DrawGroupCommand pageGroup,
        PdfCommandRecorder? annotations,
        float scale,
        in PdfIntegerRectangle tilePixels,
        in PdfIntegerRectangle pagePixels)
    {
        executionContext.ContentScopes.Reset();
        executionContext.ContentTree.Reset();
        _surface.Reset();
        _surface.UpdateContext(executionContext);
        _surface.DrawRectangle(new PdfRectangle(0, 0, _surface.Width, _surface.Height), PdfPageRasterExtensions.PaperPaint);

        TransformToTile(_surface, tilePixels, pagePixels, scale);
        _surface.ApplyPageTransformations(pdfPage.CropBox, scale: pdfPage.UserUnit);
        _surface.Process(pageGroup);

        if (annotations != null)
        {
            _surface.Process(new DrawGroupCommand(annotations));
        }
    }

    private static PdfIntegerRectangle ToPixels(in PdfRectangle rectangle, float scale)
    {
        return new(
            (int)Math.Floor(rectangle.Left * scale),
            (int)Math.Floor(rectangle.Top * scale),
            (int)Math.Ceiling(rectangle.Right * scale),
            (int)Math.Ceiling(rectangle.Bottom * scale));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_locker)
        {
            _disposed = true;

            if (!_rasterizing)
            {
                _surface.Dispose();
                _tileBlock.Dispose();
            }
        }
    }
}
