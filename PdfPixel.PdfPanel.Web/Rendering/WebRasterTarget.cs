using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Web.Emscripten;
using System;
using System.Runtime.Versioning;

namespace PdfPixel.PdfPanel.Web.Rendering;

/// <summary>
/// A target the panel draws a content tile or a page thumbnail on: a canvas in the JS canvas store, drawn in place
/// through the shared pixels of its factory.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebRasterTarget : IPdfPanelRasterTarget, IPdfPanelPooledResource<PdfIntegerSize>
{
    private readonly WebRasterTargetFactory _factory;

    /// <summary>
    /// Creates the canvas of <paramref name="width"/> by <paramref name="height"/> pixels of a target of
    /// <paramref name="factory"/>.
    /// </summary>
    public WebRasterTarget(WebRasterTargetFactory factory, int width, int height)
    {
        _factory = factory;
        Width = width;
        Height = height;
        Id = WebCanvasIds.Next();
        EmscriptenInterop.CreateCanvas(Id, width, height);
    }

    /// <summary>
    /// Gets the id of the target's canvas.
    /// </summary>
    public int Id { get; }

    /// <inheritdoc />
    public int Width { get; }

    /// <inheritdoc />
    public int Height { get; }

    /// <inheritdoc />
    public PdfIntegerSize Key => new(Width, Height);

    /// <inheritdoc />
    public long Size => (long)Width * Height * 4;

    /// <inheritdoc />
    public void Write(PdfImageSamples samples)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        using PdfPinnedMemory pixels = samples.PinPixels();

        EmscriptenInterop.WriteCanvasRgba(Id, pixels.Address, samples.Width, samples.Height);
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _factory.GetPixels(Width, Height);

    /// <inheritdoc />
    public void Unlock() => _factory.WritePixels(this);

    /// <summary>
    /// Deletes the target's canvas.
    /// </summary>
    public void Dispose() => EmscriptenInterop.DeleteCanvas(Id);
}
