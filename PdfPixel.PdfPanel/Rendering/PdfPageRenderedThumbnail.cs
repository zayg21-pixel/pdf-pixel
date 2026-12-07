using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Thumbnails;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// A finished thumbnail request of the scheduler, on its way to the panel: the request, the observer it was produced
/// with, and the thumbnail's pixels when it was produced, which the worker returns to their memory pool once the panel
/// has read them.
/// </summary>
internal sealed class PdfPageRenderedThumbnail
{
    /// <summary>
    /// Initializes the finished <paramref name="request"/>, produced with <paramref name="observer"/>, its pixels
    /// <paramref name="raster"/>.
    /// </summary>
    public PdfPageRenderedThumbnail(PdfPanelThumbnailRequest request, IPdfCancellableExecutionObserver observer, PdfPageRaster? raster)
    {
        Request = request;
        Observer = observer;
        Raster = raster;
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
    /// Gets the raster holding the thumbnail's pixels, or <see langword="null"/> when it could not be produced.
    /// </summary>
    public PdfPageRaster? Raster { get; }

    /// <summary>
    /// Gets the thumbnail as opaque 8-bit samples in the tile channel order, valid until its raster is released, or
    /// <see langword="null"/> when it could not be produced.
    /// </summary>
    public PdfImageSamples? Samples => Raster?.Samples;
}
