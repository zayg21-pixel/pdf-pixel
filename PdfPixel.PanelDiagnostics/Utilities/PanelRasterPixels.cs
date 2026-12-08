using PdfPixel.Imaging.Processing.Pipeline;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// The premultiplied BGRA pixels of a diagnostics raster target, kept as a host keeps the pixels it draws.
/// </summary>
internal sealed class PanelRasterPixels
{
    private const int BytesPerPixel = 4;

    private readonly byte[] _pixels;
    private readonly int _rowBytes;

    /// <summary>
    /// Initializes the pixels of a target of <paramref name="width"/> by <paramref name="height"/> pixels.
    /// </summary>
    public PanelRasterPixels(int width, int height)
    {
        _rowBytes = width * BytesPerPixel;
        _pixels = new byte[_rowBytes * height];
    }

    /// <summary>
    /// Gets the rows of the pixels, without padding.
    /// </summary>
    public Memory<byte> Memory => _pixels;

    /// <summary>
    /// Copies <paramref name="samples"/> to the top-left corner of the pixels.
    /// </summary>
    public void Write(PdfImageSamples samples)
    {
        int copiedBytes = samples.Width * BytesPerPixel;

        for (int rowIndex = 0; rowIndex < samples.Height; rowIndex++)
        {
            samples.GetRow(rowIndex).Slice(0, copiedBytes).CopyTo(_pixels.AsSpan(rowIndex * _rowBytes, copiedBytes));
        }
    }
}
