using PdfPixel.Imaging.Processing.Pipeline;
using System;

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
    /// at most the target's size, in the channel order of <see cref="PdfPanelTileRequests.TileChannelOrder"/>, valid only
    /// during the call.
    /// </summary>
    /// <param name="samples">The pixels drawn.</param>
    void Write(PdfImageSamples samples);

    /// <summary>
    /// Returns the pixels of the target for the panel to draw on in place until <see cref="Unlock"/>:
    /// <see cref="Height"/> rows of <see cref="Width"/> premultiplied 8-bit pixels of four channels, without padding,
    /// in the channel order of <see cref="PdfPanelTileRequests.TileChannelOrder"/>, undefined until the panel writes every
    /// one of them.
    /// </summary>
    Memory<byte> Lock();

    /// <summary>
    /// Shows the pixels drawn since <see cref="Lock"/>.
    /// </summary>
    void Unlock();
}
