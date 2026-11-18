using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Thumbnails;

/// <summary>
/// The thumbnail of one page requested from <see cref="PdfPanelThumbnails.Request"/>, held while it is wanted:
/// once rasterized it is drawn on a target rented from the requester's factory, and disposing the request cancels it
/// or returns its target. Used on the UI thread.
/// </summary>
public sealed class PdfPanelThumbnailRequest : IDisposable
{
    private readonly PdfPanelThumbnails _thumbnails;

    internal PdfPanelThumbnailRequest(PdfPanelThumbnails thumbnails, int pageNumber, IPdfPanelRasterTargetFactory targetFactory)
    {
        _thumbnails = thumbnails;
        PageNumber = pageNumber;
        TargetFactory = targetFactory;
    }

    /// <summary>
    /// Raised when the thumbnail was drawn on <see cref="Target"/>, again after it was produced again with new settings.
    /// </summary>
    public event EventHandler? Ready;

    /// <summary>
    /// Gets the 1-based number of the page.
    /// </summary>
    public int PageNumber { get; }

    /// <summary>
    /// Gets the host's target the thumbnail was drawn on, at its top-left corner, or <see langword="null"/> while it is
    /// not produced.
    /// </summary>
    public IPdfPanelRasterTarget? Target { get; private set; }

    /// <summary>
    /// Gets the size in pixels of the thumbnail drawn on <see cref="Target"/>, or <see langword="null"/> while it is not
    /// produced.
    /// </summary>
    public PdfIntegerSize? Size { get; private set; }

    /// <summary>
    /// Gets the factory the target is rented from and returned to.
    /// </summary>
    internal IPdfPanelRasterTargetFactory TargetFactory { get; }

    /// <summary>
    /// Records that the thumbnail of <paramref name="size"/> was drawn on <paramref name="target"/> and raises
    /// <see cref="Ready"/>.
    /// </summary>
    internal void SetDrawn(IPdfPanelRasterTarget target, in PdfIntegerSize size)
    {
        Target = target;
        Size = size;
        Ready?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Forgets the target, returned to its factory.
    /// </summary>
    internal void ClearTarget()
    {
        Target = null;
        Size = null;
    }

    /// <inheritdoc />
    public void Dispose() => _thumbnails.Release(this);
}
