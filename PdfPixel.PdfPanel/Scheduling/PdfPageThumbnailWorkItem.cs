using PdfPixel.Commands;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that produces a page's thumbnail as an opaque raster of the rasterizer: from the page's thumbnail
/// image when given, otherwise its content without annotations, rendered on white.
/// </summary>
internal sealed class PdfPageThumbnailWorkItem : IWorkItem
{
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPanelThumbnailRequest _request;
    private readonly PdfPanelPage _page;
    private readonly PdfImage? _pageThumbnail;
    private readonly PdfPageThumbnailRasterizer _rasterizer;
    private readonly PdfImageCacheParameters _imageCacheParameters;
    private readonly PdfOptionalContentStates? _optionalContentStates;
    private readonly IPdfCancellableExecutionObserver _observer;
    private readonly Action<PdfPageRenderedThumbnail> _onCompleted;

    /// <summary>
    /// Initializes the work item for <paramref name="request"/> of <paramref name="page"/>. The work item takes
    /// ownership of <paramref name="observer"/> and hands its thumbnail, or the lack of one when producing it failed,
    /// to <paramref name="onCompleted"/> once it finishes uncancelled.
    /// </summary>
    public PdfPageThumbnailWorkItem(
        PdfPanelThumbnailRequest request,
        PdfPanelPage page,
        PdfImage? pageThumbnail,
        PdfPageThumbnailRasterizer rasterizer,
        PdfImageCacheParameters imageCacheParameters,
        PdfOptionalContentStates? optionalContentStates,
        IPdfCancellableExecutionObserver observer,
        Action<PdfPageRenderedThumbnail> onCompleted)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        _page = page ?? throw new ArgumentNullException(nameof(page));
        _pageThumbnail = pageThumbnail;
        _rasterizer = rasterizer ?? throw new ArgumentNullException(nameof(rasterizer));
        _imageCacheParameters = imageCacheParameters ?? throw new ArgumentNullException(nameof(imageCacheParameters));
        _optionalContentStates = optionalContentStates;
        _observer = observer ?? throw new ArgumentNullException(nameof(observer));
        _onCompleted = onCompleted ?? throw new ArgumentNullException(nameof(onCompleted));
    }

    /// <inheritdoc />
    public bool IsSkippable => _observer.IsCancelled;

    /// <inheritdoc />
    public async ValueTask ProcessAsync()
    {
        var isCancelled = false;
        PdfPageRaster? raster = null;

        try
        {
            _observer.Notify();

            await _observer.YieldAsync().ConfigureAwait(false);

            raster = await ProduceRasterAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            isCancelled = true;
            throw;
        }
        finally
        {
            _observer.Dispose();

            if (!isCancelled)
            {
                _onCompleted(new PdfPageRenderedThumbnail(_request, _observer, raster));
            }
        }
    }

    private async ValueTask<PdfPageRaster> ProduceRasterAsync()
    {
        PdfImageSamples? pageThumbnail = DecodePageThumbnail();

        if (pageThumbnail != null)
        {
            return CreateRaster(pageThumbnail);
        }

        return await RenderPageAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Decodes the page's thumbnail image, fitted within the rasterizer's maximum size, or returns
    /// <see langword="null"/> when no thumbnail image is used, so the page is rendered instead.
    /// </summary>
    private PdfImageSamples? DecodePageThumbnail()
    {
        if (_pageThumbnail == null)
        {
            return null;
        }

        PdfImageDecodingParameters decodingParameters = new()
        {
            MaximumSize = _rasterizer.MaximumSize,
            ImageCacheParameters = _imageCacheParameters
        };

        lock (_page.PanelDocument.DocumentLocker)
        {
            return _pageThumbnail.DecodePixels(decodingParameters, _page.PanelDocument.Document.MemoryPool, _observer);
        }
    }

    /// <summary>
    /// Returns <paramref name="decoded"/> converted into a raster of the rasterizer.
    /// </summary>
    private PdfPageRaster CreateRaster(PdfImageSamples decoded)
    {
        PdfPageRaster raster = _rasterizer.RentRaster(decoded.Width, decoded.Height);

        try
        {
            PdfImageSamplesConverter converter = new(decoded, raster.Samples);

            for (int row = 0; row < decoded.Height; row++)
            {
                converter.Convert(decoded.GetRow(row), raster.Samples.GetRow(row));
            }
        }
        catch
        {
            raster.Dispose();
            throw;
        }

        return raster;
    }

    private async ValueTask<PdfPageRaster> RenderPageAsync()
    {
        PdfCommandRecorder? recording;

        using (LockedContent<PdfCommandRecorder> lockedRecording = _page.CacheEntry.Content.ContentCommandRecording.GetContent())
        {
            recording = lockedRecording.Content;
        }

        if (recording == null)
        {
            lock (_page.PanelDocument.DocumentLocker)
            {
                recording = _page.PanelDocument.Document.GeneratePageCommandRecording(_page.PageNumber, RenderingParameters, _observer);
            }

            await _observer.YieldAsync().ConfigureAwait(false);
        }

        return _rasterizer.Render(_page, recording, _optionalContentStates, _imageCacheParameters, _observer);
    }
}
