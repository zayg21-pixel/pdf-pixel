using PdfPixel.Annotations;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Request sent to <see cref="PdfPanelScheduler"/> to produce the content of the pages of the panel.
/// </summary>
internal sealed class ContentUpdateRequest
{
    /// <summary>
    /// Initializes the request with the settings the tiles are rasterized with and its pages.
    /// </summary>
    public ContentUpdateRequest(
        float scale,
        int tileSize,
        PdfPanelTileChannelOrder tileChannelOrder,
        bool antialias,
        long imageTileCacheCapacity,
        long wholeImageCacheCapacity,
        PdfOptionalContentStates optionalContentStates,
        PdfAnnotationStates annotationStates,
        ContentUpdatePage[] pages)
    {
        Scale = scale;
        TileSize = tileSize;
        TileChannelOrder = tileChannelOrder;
        Antialias = antialias;
        ImageTileCacheCapacity = imageTileCacheCapacity;
        WholeImageCacheCapacity = wholeImageCacheCapacity;
        OptionalContentStates = optionalContentStates;
        AnnotationStates = annotationStates;
        Pages = pages;
    }

    /// <summary>
    /// Scale the tiles are rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Edge length of a tile in device pixels.
    /// </summary>
    public int TileSize { get; }

    /// <summary>
    /// Order of the channels of the tiles' pixels.
    /// </summary>
    public PdfPanelTileChannelOrder TileChannelOrder { get; }

    /// <summary>
    /// Whether the tiles are rasterized with antialiasing.
    /// </summary>
    public bool Antialias { get; }

    /// <summary>
    /// Bytes of decoded image tiles the document keeps after a page's tiles are rasterized.
    /// </summary>
    public long ImageTileCacheCapacity { get; }

    /// <summary>
    /// Bytes of images decoded whole the document keeps after the pages the request no longer holds are evicted.
    /// </summary>
    public long WholeImageCacheCapacity { get; }

    /// <summary>
    /// ON/OFF state of the optional content groups the content is rendered with.
    /// </summary>
    public PdfOptionalContentStates OptionalContentStates { get; }

    /// <summary>
    /// States the annotations are rasterized in.
    /// </summary>
    public PdfAnnotationStates AnnotationStates { get; }

    /// <summary>
    /// Pages of the request in the order they are produced: the visible pages, then the pages ahead of them.
    /// </summary>
    public ContentUpdatePage[] Pages { get; }
}
