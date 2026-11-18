using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Thumbnails;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A finished thumbnail request of the scheduler, on its way to the panel: the request, the observer it was produced
/// with, and the thumbnail's pixels when it was produced, which return to their memory pool when it is disposed.
/// </summary>
internal sealed class PdfPageRenderedThumbnail : IDisposable
{
    private readonly PdfPageRaster? _raster;

    /// <summary>
    /// Initializes the finished <paramref name="request"/>, produced with <paramref name="observer"/>, its pixels
    /// <paramref name="raster"/>.
    /// </summary>
    public PdfPageRenderedThumbnail(PdfPanelThumbnailRequest request, IPdfCancellableExecutionObserver observer, PdfPageRaster? raster)
    {
        Request = request;
        Observer = observer;
        _raster = raster;
    }

    /// <summary>
    /// Gets the request the thumbnail was produced for.
    /// </summary>
    public PdfPanelThumbnailRequest Request { get; }

    /// <summary>
    /// Gets the observer of the request the thumbnail was produced for.
    /// </summary>
    public IPdfCancellableExecutionObserver Observer { get; }

    /// <summary>
    /// Gets the thumbnail as opaque 8-bit samples in the tile channel order, valid until it is disposed, or
    /// <see langword="null"/> when it could not be produced.
    /// </summary>
    public PdfImageSamples? Samples => _raster?.Samples;

    /// <inheritdoc />
    public void Dispose() => _raster?.Dispose();
}
