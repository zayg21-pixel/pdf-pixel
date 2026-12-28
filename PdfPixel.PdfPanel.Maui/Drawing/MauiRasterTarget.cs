using Microsoft.Maui.Graphics;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Maui.Drawing;

/// <summary>
/// A target the panel draws a content tile or a page thumbnail on: a bitmap of the platform, written in place.
/// </summary>
internal sealed class MauiRasterTarget : IPdfPanelRasterTarget, IDisposable
{
    private readonly MauiRasterTargetFactory _factory;
    private readonly MauiRasterBitmap _bitmap;

    public MauiRasterTarget(MauiRasterTargetFactory factory, int width, int height)
    {
        _factory = factory;
        _bitmap = new MauiRasterBitmap(width, height);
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
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        byte[] pixels = _factory.GetPixels(samples.Width, samples.Height);
        samples.Pixels.CopyTo(pixels);
        Show(pixels, samples.Width, samples.Height);
    }

    /// <inheritdoc />
    public Memory<byte> Lock() => _factory.GetPixels(Width, Height).AsMemory(0, MauiRasterTargetFactory.GetLength(Width, Height));

    /// <inheritdoc />
    public void Unlock() => Show(_factory.GetPixels(Width, Height), Width, Height);

    /// <summary>
    /// Draws the top-left <paramref name="width"/> by <paramref name="height"/> pixels over
    /// <paramref name="destination"/>, given in device pixels.
    /// </summary>
    public void Draw(ICanvas canvas, int width, int height, RectF destination) => _bitmap.Draw(canvas, width, height, destination);

    /// <inheritdoc />
    public void Dispose() => _bitmap.Dispose();

    private void Show(byte[] pixels, int width, int height)
    {
        _bitmap.Write(pixels, width, height);
        _factory.OnTargetDrawn();
    }
}
