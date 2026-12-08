using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Web.Emscripten;
using System;
using System.Runtime.Versioning;

namespace PdfPixel.PdfPanel.Web.Rendering;

/// <summary>
/// Hands out <see cref="WebRasterTarget"/>s, keeping the returned ones for reuse by size and deleting the canvases of
/// the others. Its targets are drawn one at a time through one buffer of pixels, put on a target's canvas when it is
/// unlocked.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebRasterTargetFactory : IPdfPanelRasterTargetFactory
{
    private readonly PdfPanelResourcePool<PdfIntegerSize, WebRasterTarget> _pool = new();
    private readonly Action? _frameRequested;
    private byte[] _pixels = [];

    /// <summary>
    /// Initializes the factory, calling <paramref name="frameRequested"/> when a target is drawn while no frame is
    /// pending.
    /// </summary>
    public WebRasterTargetFactory(Action? frameRequested) => _frameRequested = frameRequested;

    /// <summary>
    /// Gets or sets whether a frame showing the canvases as they are now is to be drawn, so drawing a target requests
    /// none.
    /// </summary>
    public bool IsFramePending { get; set; }

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height)
    {
        WebRasterTarget? target = _pool.Rent(new PdfIntegerSize(width, height));

        if (target == null)
        {
            target = new WebRasterTarget(this, width, height);
        }

        return target;
    }

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target)
    {
        if (target is not WebRasterTarget webTarget)
        {
            throw new ArgumentException("The target was not rented from this factory.", nameof(target));
        }

        if (!_pool.Release(new PdfIntegerSize(webTarget.Width, webTarget.Height), webTarget))
        {
            EmscriptenInterop.DeleteCanvas(webTarget.Id);
        }
    }

    /// <summary>
    /// Returns the pixels a target of <paramref name="width"/> by <paramref name="height"/> pixels is drawn on.
    /// </summary>
    public Memory<byte> GetPixels(int width, int height)
    {
        int length = width * height * 4;

        if (_pixels.Length < length)
        {
            _pixels = new byte[length];
        }

        return _pixels.AsMemory(0, length);
    }

    /// <summary>
    /// Puts the pixels drawn for <paramref name="target"/> on its canvas and requests a frame when none is pending.
    /// </summary>
    public unsafe void WritePixels(WebRasterTarget target)
    {
        fixed (byte* pixels = _pixels)
        {
            EmscriptenInterop.WriteCanvasRgba(target.Id, (nint)pixels, target.Width, target.Height);
        }

        if (!IsFramePending)
        {
            IsFramePending = true;
            _frameRequested?.Invoke();
        }
    }
}
