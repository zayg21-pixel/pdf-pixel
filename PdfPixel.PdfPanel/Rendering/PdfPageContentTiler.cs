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
/// Rasterizes page content and annotation commands with Snap into the tiles a content request asks for, one tile at a
/// time under the document locker, which the tiler is disposed under too.
/// </summary>
internal sealed class PdfPageContentTiler : IDisposable
{
    /// <summary>
    /// The shortest side of a tile in device pixels, unless the tile size is shorter.
    /// </summary>
    private const int SmallestTileSide = 64;

    private readonly PdfMemoryPool _memoryPool;
    private readonly PdfMemoryBlock _tileBlock;
    private readonly PdfImageSamples _tileSamples;
    private readonly PdfSnapSurface _surface;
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
        _tileSamples = PdfPageRasterExtensions.CreateRasterSamples(_tileBlock.Segment, tileSize, tileSize, channelOrder);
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
    /// Rasterizes <paramref name="tile"/>, one of the tiles of <paramref name="page"/>, at <paramref name="scale"/> with
    /// <paramref name="settings"/>: <paramref name="pageGroup"/> over the paper and <paramref name="annotations"/> over
    /// it, its images' decoded data kept with <paramref name="imageCacheParameters"/>, onto a raster rented from the
    /// document's memory pool, which the caller owns.
    /// </summary>
    /// <returns>
    /// The raster, or <see langword="null"/> when the tile's observer cancelled the rasterization or the tiler is
    /// disposed.
    /// </returns>
    public PdfPageRaster? RasterizeTile(
        ContentUpdatePage page,
        float scale,
        PdfPageTileSettings settings,
        PdfImageCacheParameters imageCacheParameters,
        DrawGroupCommand pageGroup,
        PdfCommandRecorder? annotations,
        ContentUpdateTile tile)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        if (settings == null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        if (imageCacheParameters == null)
        {
            throw new ArgumentNullException(nameof(imageCacheParameters));
        }

        if (pageGroup == null)
        {
            throw new ArgumentNullException(nameof(pageGroup));
        }

        if (tile == null)
        {
            throw new ArgumentNullException(nameof(tile));
        }

        IPdfCancellableExecutionObserver observer = tile.Observer;
        PdfIntegerRectangle pagePixels = GetPagePixels(page.Page, scale);
        PdfIntegerRectangle passPixels = PdfIntegerRectangle.Intersect(GetPassPixels(page.Tiles), pagePixels);
        PdfIntegerRectangle tilePixels = GetTilePixels(tile.GridPoint, TileSize, pagePixels);
        PdfRectangle visibleRegion = passPixels.Offset(-tilePixels.Left, -tilePixels.Top).ToRectangle();
        PdfCommandExecutionContext executionContext = CreateExecutionContext(page.Page, settings, settings.AnnotationStates, imageCacheParameters, visibleRegion, observer);

        lock (page.Page.PanelDocument.DocumentLocker)
        {
            if (_disposed || observer.IsCancelled)
            {
                return null;
            }

            try
            {
                DrawTile(executionContext, page.Page, pageGroup, annotations, scale, tilePixels);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            if (observer.IsCancelled)
            {
                return null;
            }

            PdfPageRaster raster = PdfPageRaster.Rent(_memoryPool, tilePixels.Width, tilePixels.Height, ChannelOrder, PdfPanelMemoryCategory.Tiles);
            _tileSamples.CopyRegion(new PdfIntegerRectangle(0, 0, tilePixels.Width, tilePixels.Height), raster.Samples);

            return raster;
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

        if (!regionPixels.HasArea)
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
    public static DrawGroupCommand CreatePageGroup(PdfPanelPage page, PdfCommandRecorder content)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        lock (page.PanelDocument.DocumentLocker)
        {
            return page.PdfPage.CreatePageGroup(content, PdfPageRasterExtensions.PaperPaint);
        }
    }

    /// <summary>
    /// Returns the device pixels <paramref name="tiles"/> span together, from the top-left corner of the first column
    /// and row to the bottom-right corner of the last.
    /// </summary>
    private PdfIntegerRectangle GetPassPixels(IReadOnlyList<ContentUpdateTile> tiles)
    {
        int left = int.MaxValue;
        int top = int.MaxValue;
        int right = int.MinValue;
        int bottom = int.MinValue;

        foreach (ContentUpdateTile tile in tiles)
        {
            PdfIntegerPoint gridPoint = tile.GridPoint;
            left = Math.Min(left, gridPoint.X);
            top = Math.Min(top, gridPoint.Y);
            right = Math.Max(right, gridPoint.X + 1);
            bottom = Math.Max(bottom, gridPoint.Y + 1);
        }

        return new PdfIntegerRectangle(left * TileSize, top * TileSize, right * TileSize, bottom * TileSize);
    }

    /// <summary>
    /// Creates the execution context a tile of <paramref name="page"/> is drawn with in <paramref name="settings"/>, its
    /// visible region <paramref name="visibleRegion"/> in the device space of the tile, its images' decoded data kept with
    /// <paramref name="imageCacheParameters"/>; annotations are drawn in <paramref name="annotationStates"/>, or in their
    /// default state without them.
    /// </summary>
    public static PdfCommandExecutionContext CreateExecutionContext(
        PdfPanelPage page,
        PdfPageTileSettings settings,
        PdfAnnotationStates? annotationStates,
        PdfImageCacheParameters imageCacheParameters,
        in PdfRectangle visibleRegion,
        IPdfExecutionObserver observer)
    {
        PdfCommandExecutionParameters executionParameters = new()
        {
            Antialias = settings.Antialias,
            ApplyOverprint = settings.ApplyOverprint,
            ApplyTransferFunction = settings.ApplyTransferFunction,
            CollectContent = false,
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
    /// at <paramref name="tilePixels"/>, clipped to them.
    /// </summary>
    public static void TransformToTile(PdfSnapSurface surface, in PdfIntegerRectangle tilePixels, float scale)
    {
        PdfPathBuilder tileArea = new();
        tileArea.AddRect(tilePixels.ToRectangle());

        surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateTranslation(-tilePixels.Left, -tilePixels.Top)));
        surface.Process(new DrawPathCommand(tileArea.ToPath(), new PdfPaint(PdfPaintStyle.Clip)));
        surface.Process(new ConcatMatrixCommand(PdfMatrix.CreateScale(scale, scale)));
    }

    /// <summary>
    /// Returns the pixels of the tile at <paramref name="gridPoint"/> of a grid of tiles of <paramref name="tileSize"/>
    /// pixels over the page pixels <paramref name="pagePixels"/>: a full <paramref name="tileSize"/> square inside the
    /// page; at its right and bottom edges the part of its grid cell on the page, each side rounded up to
    /// <see cref="SmallestTileSide"/> or a doubling of it within the cell, so past the page's edge.
    /// </summary>
    public static PdfIntegerRectangle GetTilePixels(in PdfIntegerPoint gridPoint, int tileSize, in PdfIntegerRectangle pagePixels)
    {
        int left = gridPoint.X * tileSize;
        int top = gridPoint.Y * tileSize;

        return new PdfIntegerRectangle(
            left,
            top,
            left + RoundUpTileSide(pagePixels.Right - left, tileSize),
            top + RoundUpTileSide(pagePixels.Bottom - top, tileSize));
    }

    /// <summary>
    /// Returns the part of the page the pixels <paramref name="pixels"/> at <paramref name="scale"/> cover, in content
    /// coordinates.
    /// </summary>
    public static PdfRectangle GetContentRectangle(in PdfIntegerRectangle pixels, float scale)
        => new(pixels.Left / scale, pixels.Top / scale, pixels.Right / scale, pixels.Bottom / scale);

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
    /// Draws the tile at <paramref name="tilePixels"/> on the tile surface, from its top-left corner: the page group over
    /// the paper and the static annotations over it, in the PDF coordinates of <paramref name="page"/>, clipped to the
    /// tile. Called under the document locker.
    /// </summary>
    private void DrawTile(
        PdfCommandExecutionContext executionContext,
        PdfPanelPage page,
        DrawGroupCommand pageGroup,
        PdfCommandRecorder? annotations,
        float scale,
        in PdfIntegerRectangle tilePixels)
    {
        executionContext.ContentScopes.Reset();
        _surface.Reset();
        _surface.UpdateContext(executionContext);

        TransformToTile(_surface, tilePixels, scale);
        _surface.Process(new ConcatMatrixCommand(page.PdfToPageMatrix));
        _surface.Process(pageGroup);

        if (annotations != null)
        {
            _surface.Process(new DrawGroupCommand(annotations));
        }
    }

    private static int RoundUpTileSide(int length, int tileSize)
    {
        int side = SmallestTileSide;

        while (side < length && side < tileSize)
        {
            side *= 2;
        }

        return Math.Min(side, tileSize);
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
        _disposed = true;
        _surface.Dispose();
        _tileBlock.Dispose();
    }
}
