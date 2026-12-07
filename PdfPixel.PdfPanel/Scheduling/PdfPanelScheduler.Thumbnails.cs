using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Scheduling;

internal sealed partial class PdfPanelScheduler
{
    private readonly object _thumbnailLocker = new();
    private readonly Dictionary<PdfPanelThumbnailRequest, IPdfCancellableExecutionObserver?> _thumbnailRequests = [];
    private PdfPanelThumbnailSchedulingSettings _thumbnailSettings;
    private PdfPageThumbnailRasterizer? _thumbnailRasterizer;

    /// <summary>
    /// Sets how thumbnails are produced, for the requests made from now on.
    /// </summary>
    public void SetThumbnailSettings(PdfPanelThumbnailSchedulingSettings settings)
    {
        lock (_thumbnailLocker)
        {
            _thumbnailSettings = settings;
        }
    }

    /// <summary>
    /// Starts producing the thumbnail of <paramref name="request"/>; <see cref="PdfPanelDocument.ThumbnailRendered"/> is
    /// raised when it is produced.
    /// </summary>
    public void RequestThumbnail(PdfPanelThumbnailRequest request)
    {
        lock (_thumbnailLocker)
        {
            EnqueueThumbnailRequest(request);
        }
    }

    /// <summary>
    /// Cancels producing the thumbnail of <paramref name="request"/>.
    /// </summary>
    public void CancelThumbnail(PdfPanelThumbnailRequest request)
    {
        lock (_thumbnailLocker)
        {
            if (_thumbnailRequests.TryGetValue(request, out IPdfCancellableExecutionObserver? observer))
            {
                _thumbnailRequests.Remove(request);
                observer?.Cancel();
                observer?.Dispose();
            }
        }
    }

    /// <summary>
    /// Cancels the queued or running thumbnail items, keeping their requests so that
    /// <see cref="RequeueThumbnailRequests"/> queues them again.
    /// </summary>
    private void CancelThumbnails()
    {
        lock (_thumbnailLocker)
        {
            foreach (PdfPanelThumbnailRequest request in _thumbnailRequests.Keys.ToList())
            {
                IPdfCancellableExecutionObserver? observer = _thumbnailRequests[request];
                observer?.Cancel();
                observer?.Dispose();
                _thumbnailRequests[request] = null;
            }
        }
    }

    private void RequeueThumbnailRequests()
    {
        lock (_thumbnailLocker)
        {
            foreach (PdfPanelThumbnailRequest request in _thumbnailRequests.Keys.ToList())
            {
                EnqueueThumbnailRequest(request);
            }
        }
    }

    private void EnqueueThumbnailRequest(PdfPanelThumbnailRequest request)
    {
        IPdfCancellableExecutionObserver observer = _observerFactory.CreateContentObserver(request.PageNumber);
        _thumbnailRequests[request] = observer;
        _processingQueue.Enqueue(new PdfPageThumbnailWorkItem(
            request,
            _panelDocument.Pages[request.PageNumber - 1],
            GetPageThumbnail(request.PageNumber),
            GetThumbnailRasterizer(),
            _thumbnailSettings.ImageCacheParameters,
            _panelDocument.OptionalContentStates,
            observer,
            _panelDocument.NotifyThumbnailRendered));
    }

    /// <summary>
    /// Returns the rasterizer every thumbnail is rendered with, created again when the maximum thumbnail size or the
    /// channel order changes.
    /// </summary>
    private PdfPageThumbnailRasterizer GetThumbnailRasterizer()
    {
        PdfPageThumbnailRasterizer? rasterizer = _thumbnailRasterizer;

        if (rasterizer == null
            || rasterizer.MaximumSize != _thumbnailSettings.RenderMaximumSize
            || rasterizer.ChannelOrder != _thumbnailSettings.ChannelOrder)
        {
            lock (_panelDocument.DocumentLocker)
            {
                rasterizer?.Dispose();
                rasterizer = new PdfPageThumbnailRasterizer(_thumbnailSettings.RenderMaximumSize, _thumbnailSettings.ChannelOrder, _panelDocument, _surfaceParameters);
            }

            _thumbnailRasterizer = rasterizer;
        }

        return rasterizer;
    }

    private PdfImage? GetPageThumbnail(int pageNumber)
    {
        if (!_thumbnailSettings.UsePageThumbnails)
        {
            return null;
        }

        return _panelDocument.Pages[pageNumber - 1].PdfPage.Thumbnail;
    }

    /// <summary>
    /// Completes the request <paramref name="thumbnail"/> was produced for, on the UI thread: returns whether it is
    /// still waiting for that production, forgetting it when it is.
    /// </summary>
    public bool CompleteThumbnail(PdfPageRenderedThumbnail thumbnail)
    {
        lock (_thumbnailLocker)
        {
            if (!_thumbnailRequests.TryGetValue(thumbnail.Request, out IPdfCancellableExecutionObserver? observer)
                || observer != thumbnail.Observer)
            {
                return false;
            }

            _thumbnailRequests.Remove(thumbnail.Request);

            return true;
        }
    }
}
