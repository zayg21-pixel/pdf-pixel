using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Scheduling;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Thumbnails;

/// <summary>
/// Page thumbnails of the panel, produced for the requests the host holds, each drawn on a target of
/// <see cref="RenderMaximumSize"/> rented from the requester's factory.
/// </summary>
public sealed class PdfPanelThumbnails : IDisposable
{
    internal const bool DefaultUsePageThumbnails = false;

    internal static readonly PdfIntegerSize DefaultRenderMaximumSize = new(400, 400);

    private readonly PdfPanelDocument _panelDocument;
    private readonly PdfPanelScheduler _scheduler;
    private readonly HashSet<PdfPanelThumbnailRequest> _requests = [];
    private bool _usePageThumbnails = DefaultUsePageThumbnails;
    private PdfIntegerSize _renderMaximumSize = DefaultRenderMaximumSize;
    private PdfPanelTileChannelOrder _channelOrder = PdfPanelRenderer.DefaultTileChannelOrder;
    private long _imageTileCacheCapacity = PdfPanelRenderer.DefaultImageTileCacheCapacity;
    private long _wholeImageCacheCapacity = PdfPanelRenderer.DefaultWholeImageCacheCapacity;

    internal PdfPanelThumbnails(PdfPanelDocument panelDocument, PdfPanelScheduler scheduler)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        UpdateSchedulingSettings();
        _panelDocument.ThumbnailRendered += OnThumbnailRendered;
    }

    /// <summary>
    /// Whether the page's embedded thumbnail image is used when present.
    /// </summary>
    public bool UsePageThumbnails
    {
        get => _usePageThumbnails;

        set
        {
            if (_usePageThumbnails != value)
            {
                _usePageThumbnails = value;
                UpdateSchedulingSettings();
                Clear();
            }
        }
    }

    /// <summary>
    /// Size in pixels a thumbnail is fitted within.
    /// </summary>
    public PdfIntegerSize RenderMaximumSize
    {
        get => _renderMaximumSize;

        set
        {
            if (_renderMaximumSize != value)
            {
                _renderMaximumSize = value;
                UpdateSchedulingSettings();
                Clear();
            }
        }
    }

    /// <summary>
    /// Order of the channels of the thumbnails' pixels.
    /// </summary>
    internal PdfPanelTileChannelOrder ChannelOrder
    {
        get => _channelOrder;

        set
        {
            if (_channelOrder != value)
            {
                _channelOrder = value;
                UpdateSchedulingSettings();
                Clear();
            }
        }
    }

    /// <summary>
    /// Bytes of decoded image tiles the document keeps after a thumbnail is rasterized.
    /// </summary>
    internal long ImageTileCacheCapacity
    {
        get => _imageTileCacheCapacity;

        set
        {
            if (_imageTileCacheCapacity != value)
            {
                _imageTileCacheCapacity = value;
                UpdateSchedulingSettings();
            }
        }
    }

    /// <summary>
    /// Bytes of images decoded whole the document keeps after a thumbnail is rasterized.
    /// </summary>
    internal long WholeImageCacheCapacity
    {
        get => _wholeImageCacheCapacity;

        set
        {
            if (_wholeImageCacheCapacity != value)
            {
                _wholeImageCacheCapacity = value;
                UpdateSchedulingSettings();
            }
        }
    }

    /// <summary>
    /// Returns the size in pixels of the thumbnail of a page, or <see langword="null"/> when the page has none.
    /// </summary>
    /// <param name="pageNumber">1-based page number.</param>
    public PdfSize? GetSize(int pageNumber)
    {
        PdfImage? pageThumbnail = GetPageThumbnail(pageNumber);

        if (pageThumbnail != null)
        {
            return GetDecodedSize(pageThumbnail);
        }

        PdfIntegerSize renderSize = PdfPageThumbnailRasterizer.GetRenderSize(_panelDocument.Pages[pageNumber - 1].Size, _renderMaximumSize);

        return new PdfSize(renderSize.Width, renderSize.Height);
    }

    /// <summary>
    /// Requests the thumbnail of a page, drawn once produced on a target rented from <paramref name="targetFactory"/>;
    /// disposing the returned request cancels it or returns its target.
    /// </summary>
    /// <param name="pageNumber">1-based page number.</param>
    /// <param name="targetFactory">The factory the thumbnail's target is rented from and returned to.</param>
    public PdfPanelThumbnailRequest Request(int pageNumber, IPdfPanelRasterTargetFactory targetFactory)
    {
        if (pageNumber < 1 || pageNumber > _panelDocument.Pages.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber));
        }

        if (targetFactory == null)
        {
            throw new ArgumentNullException(nameof(targetFactory));
        }

        PdfPanelThumbnailRequest request = new(this, pageNumber, targetFactory);
        _requests.Add(request);
        _scheduler.RequestThumbnail(request);

        return request;
    }

    /// <summary>
    /// Produces the thumbnail of every request again, each keeping its target until the new one is drawn.
    /// </summary>
    internal void Clear()
    {
        foreach (PdfPanelThumbnailRequest request in _requests)
        {
            _scheduler.CancelThumbnail(request);
            _scheduler.RequestThumbnail(request);
        }
    }

    /// <summary>
    /// Forgets <paramref name="request"/>, cancelling it while it is pending and returning its target; does nothing
    /// when it was already released.
    /// </summary>
    internal void Release(PdfPanelThumbnailRequest request)
    {
        if (!_requests.Remove(request))
        {
            return;
        }

        CancelRequest(request);
    }

    private void CancelRequest(PdfPanelThumbnailRequest request)
    {
        _scheduler.CancelThumbnail(request);

        if (request.Target != null)
        {
            request.TargetFactory.Release(request.Target);
            request.ClearTarget();
        }
    }

    /// <summary>
    /// Draws <paramref name="thumbnail"/> on the target of its request, still held and waiting for it, rented at
    /// <see cref="RenderMaximumSize"/> unless it holds one of that size.
    /// </summary>
    private void OnThumbnailRendered(PdfPageRenderedThumbnail thumbnail)
    {
        using (thumbnail)
        {
            PdfPanelThumbnailRequest request = thumbnail.Request;

            if (!_scheduler.CompleteThumbnail(thumbnail) || !_requests.Contains(request))
            {
                return;
            }

            if (thumbnail.Samples == null)
            {
                return;
            }

            IPdfPanelRasterTarget? target = request.Target;

            if (target != null && (target.Width != _renderMaximumSize.Width || target.Height != _renderMaximumSize.Height))
            {
                request.TargetFactory.Release(target);
                request.ClearTarget();
                target = null;
            }

            if (target == null)
            {
                target = request.TargetFactory.Rent(_renderMaximumSize.Width, _renderMaximumSize.Height);
            }

            target.Write(thumbnail.Samples);
            request.SetDrawn(target, new PdfIntegerSize(thumbnail.Samples.Width, thumbnail.Samples.Height));
        }
    }

    private void UpdateSchedulingSettings()
    {
        PdfImageCacheParameters imageCacheParameters = new()
        {
            TileCacheCapacity = _imageTileCacheCapacity,
            WholeImageCacheCapacity = _wholeImageCacheCapacity
        };
        PdfPanelThumbnailSchedulingSettings settings = new()
        {
            UsePageThumbnails = _usePageThumbnails,
            RenderMaximumSize = _renderMaximumSize,
            ChannelOrder = _channelOrder,
            ImageCacheParameters = imageCacheParameters
        };

        _scheduler.SetThumbnailSettings(settings);
    }

    private PdfImage? GetPageThumbnail(int pageNumber)
    {
        if (!_usePageThumbnails)
        {
            return null;
        }

        return _panelDocument.Pages[pageNumber - 1].PdfPage.Thumbnail;
    }

    /// <summary>
    /// Size <see cref="PdfImage.DecodePixels"/> produces for <paramref name="pageThumbnail"/> with
    /// <see cref="RenderMaximumSize"/> as the maximum size.
    /// </summary>
    private PdfSize GetDecodedSize(PdfImage pageThumbnail)
    {
        float scale = Math.Min(
            (float)_renderMaximumSize.Width / pageThumbnail.Width,
            (float)_renderMaximumSize.Height / pageThumbnail.Height);

        if (scale >= 1)
        {
            return new PdfSize(pageThumbnail.Width, pageThumbnail.Height);
        }

        return new PdfSize(
            Math.Max(1, (int)(pageThumbnail.Width * scale)),
            Math.Max(1, (int)(pageThumbnail.Height * scale)));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _panelDocument.ThumbnailRendered -= OnThumbnailRendered;

        foreach (PdfPanelThumbnailRequest request in _requests)
        {
            CancelRequest(request);
        }

        _requests.Clear();
    }
}
