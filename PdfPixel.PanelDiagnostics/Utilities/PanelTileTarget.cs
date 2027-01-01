using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A tile target of a <see cref="PanelTileLog"/> that keeps its pixels and reports its writes to the log.
/// </summary>
internal sealed class PanelTileTarget : IPdfPanelRasterTarget, IPdfPanelPooledResource<PdfIntegerSize>
{
    private readonly PanelTileLog _log;
    private readonly PanelRasterPixels _pixels;

    public PanelTileTarget(PanelTileLog log, int width, int height)
    {
        _log = log;
        _pixels = new PanelRasterPixels(width, height);
        Width = width;
        Height = height;
    }

    /// <inheritdoc />
    public int Width { get; }

    /// <inheritdoc />
    public int Height { get; }

    /// <inheritdoc />
    public PdfIntegerSize Key => new(Width, Height);

    /// <inheritdoc />
    public long Size => _pixels.Memory.Length;

    /// <summary>
    /// Gets the premultiplied pixels in the panel's channel order, without padding.
    /// </summary>
    public ReadOnlyMemory<byte> Pixels => _pixels.Memory;

    /// <inheritdoc />
    public void Write(PdfImageSamples samples)
    {
        _pixels.Write(samples);
        _log.OnTileWritten();
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _pixels.Memory;

    /// <inheritdoc />
    public void Unlock() => _log.OnTileWritten();

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
