using Microsoft.Extensions.Logging;
using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Commands.Execution;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.Snap;
using System;
using System.Threading;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Renders page thumbnails with Snap on one surface the size of the largest thumbnail, into opaque rasters rented from
/// the document's memory pool.
/// </summary>
internal sealed class PdfPageThumbnailRasterizer : IDisposable
{
    private readonly object _locker = new();
    private readonly PdfMemoryPool _memoryPool;
    private readonly PdfMemoryBlock _surfaceBlock;
    private readonly PdfImageSamples _surfaceSamples;
    private readonly PdfSnapSurface _surface;
    private bool _rendering;
    private bool _disposed;

    /// <summary>
    /// Initializes a rasterizer of thumbnails fitted within <paramref name="maximumSize"/>.
    /// </summary>
    /// <param name="maximumSize">Size in pixels a thumbnail is fitted within.</param>
    /// <param name="channelOrder">Order of the channels of the thumbnails' pixels.</param>
    /// <param name="panelDocument">Document whose pages are rendered.</param>
    /// <param name="surfaceParameters">Parameters of the Snap surface the thumbnails are rendered on.</param>
    public PdfPageThumbnailRasterizer(
        in PdfIntegerSize maximumSize,
        PdfPanelTileChannelOrder channelOrder,
        PdfPanelDocument panelDocument,
        PdfSnapSurfaceParameters surfaceParameters)
    {
        if (panelDocument == null)
        {
            throw new ArgumentNullException(nameof(panelDocument));
        }

        MaximumSize = maximumSize;
        ChannelOrder = channelOrder;

        PdfCommandExecutionContext initialContext = new(
            new PdfCommandExecutionParameters(),
            panelDocument.Document.OptionalContentProperties.GetDefaultStates(),
            PdfAnnotationStates.Empty,
            new PdfCancellationExecutionObserver(CancellationToken.None));

        int surfaceWidth = Math.Max(1, maximumSize.Width);
        int surfaceHeight = Math.Max(1, maximumSize.Height);

        _memoryPool = panelDocument.Document.MemoryPool;
        _surfaceBlock = _memoryPool.Rent(surfaceWidth * surfaceHeight * PdfPageRasterExtensions.RasterBytesPerPixel, (int)PdfPanelMemoryCategory.Surfaces);
        _surfaceSamples = PdfPageRasterExtensions.CreateRasterSamples(_surfaceBlock.Memory, surfaceWidth, surfaceHeight, channelOrder);
        _surface = new PdfSnapSurface(_surfaceSamples, surfaceParameters, initialContext, panelDocument.Document.LoggerFactory.CreateLogger<PdfSnapSurface>());
    }

    /// <summary>
    /// Gets the size in pixels a thumbnail is fitted within.
    /// </summary>
    public PdfIntegerSize MaximumSize { get; }

    /// <summary>
    /// Gets the order of the channels of the thumbnails' pixels.
    /// </summary>
    public PdfPanelTileChannelOrder ChannelOrder { get; }

    /// <summary>
    /// Rents a thumbnail raster of <paramref name="width"/> by <paramref name="height"/> pixels, at most
    /// <see cref="MaximumSize"/>, in <see cref="ChannelOrder"/> from the document's memory pool; its pixels are undefined.
    /// </summary>
    public PdfPageRaster RentRaster(int width, int height) => PdfPageRaster.Rent(_memoryPool, width, height, ChannelOrder, PdfPanelMemoryCategory.Thumbnails);

    /// <summary>
    /// Renders <paramref name="recording"/>, the content of <paramref name="page"/>, fitted within
    /// <see cref="MaximumSize"/> over white paper and returns it as an opaque raster rented with
    /// <see cref="RentRaster"/>; throws
    /// <see cref="OperationCanceledException"/> once the rasterizer is disposed.
    /// </summary>
    /// <param name="page">The page the recording belongs to.</param>
    /// <param name="recording">The content commands of the page.</param>
    /// <param name="optionalContentStates">
    /// The optional content states to render with, or <see langword="null"/> for the document's default configuration.
    /// </param>
    /// <param name="imageCacheParameters">When the decoded data of the images drawn is dropped.</param>
    /// <param name="observer">The observer that cancels the rendering.</param>
    public PdfPageRaster Render(
        PdfPanelPage page,
        PdfCommandRecorder recording,
        PdfOptionalContentStates? optionalContentStates,
        PdfImageCacheParameters imageCacheParameters,
        IPdfCancellableExecutionObserver observer)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        if (recording == null)
        {
            throw new ArgumentNullException(nameof(recording));
        }

        if (imageCacheParameters == null)
        {
            throw new ArgumentNullException(nameof(imageCacheParameters));
        }

        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        lock (_locker)
        {
            if (_disposed)
            {
                throw new OperationCanceledException();
            }

            _rendering = true;
        }

        try
        {
            return RenderPage(page, recording, optionalContentStates, imageCacheParameters, observer);
        }
        finally
        {
            lock (page.PanelDocument.DocumentLocker)
            {
                lock (_locker)
                {
                    _rendering = false;

                    if (_disposed)
                    {
                        _surface.Dispose();
                        _surfaceBlock.Dispose();
                    }
                }
            }
        }
    }

    /// <summary>
    /// Returns the size in pixels a page of <paramref name="pageSize"/> is rendered at when fitted within <paramref name="maximumSize"/>.
    /// </summary>
    public static PdfIntegerSize GetRenderSize(in PdfSize pageSize, in PdfIntegerSize maximumSize)
    {
        float scale = GetRenderScale(pageSize, maximumSize);

        return new PdfIntegerSize(
            Math.Max(1, (int)Math.Round(pageSize.Width * scale)),
            Math.Max(1, (int)Math.Round(pageSize.Height * scale)));
    }

    /// <summary>
    /// Renders <paramref name="recording"/> under the document locker, the page group and the replay together.
    /// </summary>
    private PdfPageRaster RenderPage(
        PdfPanelPage page,
        PdfCommandRecorder recording,
        PdfOptionalContentStates? optionalContentStates,
        PdfImageCacheParameters imageCacheParameters,
        IPdfCancellableExecutionObserver observer)
    {
        PdfSize pageSize = page.Size;
        PdfIntegerSize renderSize = GetRenderSize(pageSize, MaximumSize);
        float renderScale = GetRenderScale(pageSize, MaximumSize);
        PdfIntegerRectangle renderPixels = new(0, 0, Math.Min(renderSize.Width, _surface.Width), Math.Min(renderSize.Height, _surface.Height));
        PdfCommandExecutionParameters executionParameters = new()
        {
            DeviceColorMapping = page.PdfPage.DeviceColorMapping,
            ImageCacheParameters = imageCacheParameters
        };
        PdfOptionalContentStates statesToRender;

        if (optionalContentStates != null)
        {
            statesToRender = optionalContentStates;
        }
        else
        {
            statesToRender = page.PanelDocument.Document.OptionalContentProperties.GetDefaultStates();
        }

        PdfCommandExecutionContext executionContext = new(
            executionParameters,
            statesToRender,
            PdfAnnotationStates.Empty,
            observer);

        PdfPathBuilder renderAreaBuilder = new();
        renderAreaBuilder.AddRect(new PdfRectangle(renderPixels.Left, renderPixels.Top, renderPixels.Right, renderPixels.Bottom));
        PdfPath renderArea = renderAreaBuilder.ToPath();

        PdfPageRaster raster;

        lock (page.PanelDocument.DocumentLocker)
        {
            DrawGroupCommand pageGroup = page.PdfPage.CreatePageGroup(recording);

            _surface.Reset();
            _surface.UpdateContext(executionContext);
            _surface.DrawRectangle(new PdfRectangle(0, 0, _surface.Width, _surface.Height), PdfPageRasterExtensions.PaperPaint);
            _surface.Process(new DrawPathCommand(renderArea, new PdfPaint(PdfPaintStyle.Clip)));
            _surface.Concat(PdfMatrix.CreateScale(renderScale, renderScale));
            _surface.ApplyPageTransformations(page.PdfPage.CropBox, scale: page.PdfPage.UserUnit);
            _surface.Process(pageGroup);

            raster = RentRaster(renderPixels.Width, renderPixels.Height);
        }

        _surfaceSamples.CopyRegion(renderPixels, raster.Samples);

        return raster;
    }

    private static float GetRenderScale(in PdfSize pageSize, in PdfIntegerSize maximumSize)
        => Math.Min(maximumSize.Width / pageSize.Width, maximumSize.Height / pageSize.Height);

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_locker)
        {
            _disposed = true;

            if (!_rendering)
            {
                _surface.Dispose();
                _surfaceBlock.Dispose();
            }
        }
    }
}
