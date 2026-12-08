using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A tile target of a <see cref="PanelTileLog"/> that keeps its pixels and reports its writes to the log.
/// </summary>
internal sealed class PanelTileTarget : IPdfPanelRasterTarget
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
    public void Write(PdfImageSamples samples)
    {
        _pixels.Write(samples);
        _log.OnTileWritten();
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _pixels.Memory;

    /// <inheritdoc />
    public void Unlock() => _log.OnTileWritten();
}
