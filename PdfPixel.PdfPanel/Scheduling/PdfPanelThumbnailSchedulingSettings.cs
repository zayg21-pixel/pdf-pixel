using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Settings that control how <see cref="PdfPanelScheduler"/> produces thumbnails.
/// </summary>
internal struct PdfPanelThumbnailSchedulingSettings
{
    /// <summary>
    /// Whether the page's thumbnail image is used when the page has one.
    /// </summary>
    public bool UsePageThumbnails { get; set; }

    /// <summary>
    /// Size in pixels a thumbnail is fitted within.
    /// </summary>
    public PdfIntegerSize RenderMaximumSize { get; set; }

    /// <summary>
    /// Order of the channels of the thumbnails' pixels.
    /// </summary>
    public PdfPanelTileChannelOrder ChannelOrder { get; set; }

    /// <summary>
    /// When the decoded data of the images a thumbnail draws is dropped from the document's image cache.
    /// </summary>
    public PdfImageCacheParameters ImageCacheParameters { get; set; }
}
