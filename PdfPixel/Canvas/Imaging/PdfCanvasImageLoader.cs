using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// What the loaders of the image file formats share.
/// </summary>
internal abstract class PdfCanvasImageLoader
{
    private readonly ILogger _logger;

    protected PdfCanvasImageLoader(PdfCanvasResources resources)
    {
        Resources = resources;
        _logger = resources.LoggerFactory.CreateLogger(GetType());
    }

    /// <summary>
    /// Gets the resources the images are decoded with.
    /// </summary>
    protected PdfCanvasResources Resources { get; }

    /// <summary>
    /// Returns the color space of the ICC <paramref name="profile"/> of a file, or <see langword="null"/> when there is
    /// none or it does not fit <paramref name="componentCount"/> components.
    /// </summary>
    protected PdfIccColorSpaceConverter? GetProfileColorSpace(byte[]? profile, int componentCount)
    {
        if (profile == null)
        {
            return null;
        }

        PdfIccColorSpaceConverter colorSpace = new(componentCount, alternate: null, profile, range: null, metadata: null);

        if (colorSpace.Profile == null || colorSpace.Profile.ChannelsCount != componentCount)
        {
            _logger.LogWarning("The ICC profile of an image file is ignored: it is not valid for {ComponentCount} components.", componentCount);

            return null;
        }

        return colorSpace;
    }
}
