using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Caching;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Wpf.Drawing;
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PdfPixel.PdfPanel.Wpf;

/// <summary>
/// A target a <see cref="WpfPdfPanel"/> draws a content tile or a page thumbnail on: a premultiplied BGRA bitmap,
/// written in place.
/// </summary>
public sealed class WpfPdfPanelRasterTarget : IPdfPanelRasterTarget, IPdfPanelPooledResource<PdfIntegerSize>
{
    private const double BitmapDpi = 96;

    internal WpfPdfPanelRasterTarget(int width, int height)
        => Bitmap = new WriteableBitmap(width, height, BitmapDpi, BitmapDpi, PixelFormats.Pbgra32, null);

    /// <summary>
    /// Gets the bitmap the pixels are written to.
    /// </summary>
    public WriteableBitmap Bitmap { get; }

    /// <inheritdoc />
    public int Width => Bitmap.PixelWidth;

    /// <inheritdoc />
    public int Height => Bitmap.PixelHeight;

    /// <inheritdoc />
    public PdfIntegerSize Key => new(Width, Height);

    /// <inheritdoc />
    public long Size => (long)Bitmap.BackBufferStride * Bitmap.PixelHeight;

    /// <inheritdoc />
    public void Write(PdfImageSamples samples)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        using PdfPinnedMemory pixels = samples.PinPixels();

        Bitmap.WritePixels(new Int32Rect(0, 0, samples.Width, samples.Height), pixels.Address, samples.RowBytes * samples.Height, samples.RowBytes);
    }

    /// <inheritdoc />
    public Memory<byte> Lock()
    {
        Bitmap.Lock();

        return new WpfBackBufferMemory(Bitmap).Memory;
    }

    /// <inheritdoc />
    public void Unlock()
    {
        Bitmap.AddDirtyRect(new Int32Rect(0, 0, Bitmap.PixelWidth, Bitmap.PixelHeight));
        Bitmap.Unlock();
    }

    /// <summary>
    /// Does nothing: the bitmap is freed when nothing references it.
    /// </summary>
    public void Dispose()
    {
    }
}
