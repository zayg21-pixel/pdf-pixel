using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Thumbnails;
using PdfPixel.PdfPanel.Web.Emscripten;
using PdfPixel.Memory;
using System.Runtime.Versioning;

namespace PdfPixel.PdfPanel.Web.Rendering;

/// <summary>
/// The pixels of a page thumbnail as a canvas in the JS canvas store.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebThumbnailResource : IPdfPanelThumbnailResource
{
    /// <summary>
    /// Creates the canvas of the thumbnail and puts <paramref name="samples"/>, opaque 8-bit RGBA, on it.
    /// </summary>
    public WebThumbnailResource(PdfImageSamples samples)
    {
        Id = WebCanvasIds.Next();
        EmscriptenInterop.CreateCanvas(Id, samples.Width, samples.Height);

        using PdfPinnedMemory pixels = samples.PinPixels();

        EmscriptenInterop.WriteCanvasRgba(Id, pixels.Address, samples.Width, samples.Height);
    }

    /// <summary>
    /// Gets the id of the thumbnail's canvas.
    /// </summary>
    public int Id { get; }

    /// <inheritdoc />
    public void Dispose() => EmscriptenInterop.DeleteCanvas(Id);
}
