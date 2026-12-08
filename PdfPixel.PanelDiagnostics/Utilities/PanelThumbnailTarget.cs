using PdfPixel.Imaging.Encoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A thumbnail target of a <see cref="PanelThumbnailTargetFactory"/> that keeps its pixels, saving each thumbnail
/// written on it as a PNG file when the factory has a directory.
/// </summary>
internal sealed class PanelThumbnailTarget : IPdfPanelRasterTarget
{
    private readonly PanelThumbnailTargetFactory _factory;
    private readonly PanelRasterPixels _pixels;

    public PanelThumbnailTarget(PanelThumbnailTargetFactory factory, int width, int height)
    {
        _factory = factory;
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

        string? path = _factory.NextOutputPath();

        if (path != null)
        {
            File.WriteAllBytes(path, PdfImageSamplesPngEncoder.Encode(samples));
        }
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _pixels.Memory;

    /// <inheritdoc />
    public void Unlock()
    {
    }
}
