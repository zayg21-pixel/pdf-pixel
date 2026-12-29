using PdfPixel.Commands;
using PdfPixel.Imaging;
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
        float referenceScale,
        int tileSize,
        PdfPanelTileChannelOrder tileChannelOrder,
        bool antialias,
        PdfColorantSeparation colorantSeparation,
        bool applyTransferFunction,
        PdfImageCacheParameters imageCacheParameters,
        PdfOptionalContentStates optionalContentStates,
        ContentUpdatePage[] pages)
    {
        Scale = scale;
        ReferenceScale = referenceScale;
        TileSize = tileSize;
        TileChannelOrder = tileChannelOrder;
        Antialias = antialias;
        ColorantSeparation = colorantSeparation;
        ApplyTransferFunction = applyTransferFunction;
        ImageCacheParameters = imageCacheParameters;
        OptionalContentStates = optionalContentStates;
        Pages = pages;
    }

    /// <summary>
    /// Scale the tiles are rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Scale at which the pages are displayed at a zoom of 100%.
    /// </summary>
    public float ReferenceScale { get; }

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
    /// When the tiles are rasterized with overprint and spot colorants.
    /// </summary>
    public PdfColorantSeparation ColorantSeparation { get; }

    /// <summary>
    /// Whether the tiles are rasterized with the content's transfer functions.
    /// </summary>
    public bool ApplyTransferFunction { get; }

    /// <summary>
    /// How the decoded data of the images the tiles draw is kept.
    /// </summary>
    public PdfImageCacheParameters ImageCacheParameters { get; }

    /// <summary>
    /// ON/OFF state of the optional content groups the content is rendered with.
    /// </summary>
    public PdfOptionalContentStates OptionalContentStates { get; }

    /// <summary>
    /// Visible pages of the request in the order they are produced.
    /// </summary>
    public ContentUpdatePage[] Pages { get; }
}
