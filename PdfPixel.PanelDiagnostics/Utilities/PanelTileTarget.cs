using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A tile target of a <see cref="PanelTileLog"/> that keeps no pixels and reports its writes to the log.
/// </summary>
internal sealed class PanelTileTarget : IPdfPanelRasterTarget
{
    private readonly PanelTileLog _log;

    public PanelTileTarget(PanelTileLog log, int width, int height)
    {
        _log = log;
        Width = width;
        Height = height;
    }

    /// <inheritdoc />
    public int Width { get; }

    /// <inheritdoc />
    public int Height { get; }

    /// <inheritdoc />
    public void Write(PdfImageSamples samples) => _log.OnTileWritten();
}
