using PdfPixel.Imaging.Processing.Pipeline;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// The host's pixels the panel draws a content tile or a page thumbnail on (e.g. a bitmap), rented from an
/// <see cref="IPdfPanelRasterTargetFactory"/> and returned to it when no longer shown. Called on the UI thread.
/// </summary>
public interface IPdfPanelRasterTarget
{
    /// <summary>
    /// Gets the width of the target in pixels.
    /// </summary>
    int Width { get; }

    /// <summary>
    /// Gets the height of the target in pixels.
    /// </summary>
    int Height { get; }

    /// <summary>
    /// Replaces the pixels at the top-left corner of the target with <paramref name="samples"/>: opaque 8-bit pixels of
    /// at most the target's size, in the channel order of <see cref="PdfPanelRenderer.TileChannelOrder"/>, valid only
    /// during the call.
    /// </summary>
    /// <param name="samples">The pixels drawn.</param>
    void Write(PdfImageSamples samples);
}
