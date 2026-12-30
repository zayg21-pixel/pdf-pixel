using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Export;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A thumbnail target of a <see cref="PanelThumbnailTargetFactory"/> that keeps its pixels, saving each thumbnail
/// written on it as a PNG file when the factory has a directory.
/// </summary>
internal sealed class PanelThumbnailTarget : IPdfPanelRasterTarget, IPdfPanelPooledResource<PdfIntegerSize>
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
    public PdfIntegerSize Key => new(Width, Height);

    /// <inheritdoc />
    public long Size => _pixels.Memory.Length;

    /// <inheritdoc />
    public void Write(PdfImageSamples samples)
    {
        _pixels.Write(samples);

        string? path = _factory.NextOutputPath();

        if (path != null)
        {
            using FileStream output = File.Create(path);
            samples.WritePng(output, PdfDeviceRgbColorSpaceConverter.Instance, PdfImageSamplesPngOptions.Default);
        }
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _pixels.Memory;

    /// <inheritdoc />
    public void Unlock()
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
