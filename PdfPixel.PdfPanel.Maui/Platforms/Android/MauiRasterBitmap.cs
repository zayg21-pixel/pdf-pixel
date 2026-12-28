using Android.Graphics;
using Microsoft.Maui.Graphics.Platform;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.PdfPanel.Maui.Drawing;

/// <summary>
/// An Android bitmap of opaque RGBA pixels, written in place and drawn with smooth scaling.
/// </summary>
internal sealed class MauiRasterBitmap : IDisposable
{
    private const int BytesPerPixel = 4;

    private static readonly Paint SmoothPaint = new() { FilterBitmap = true };

    private readonly Bitmap _bitmap;

    public MauiRasterBitmap(int width, int height)
    {
        Bitmap? bitmap = Bitmap.CreateBitmap(width, height, Bitmap.Config.Argb8888 ?? throw new NotSupportedException("The device has no RGBA bitmaps."));

        _bitmap = bitmap ?? throw new InvalidOperationException("The bitmap could not be created.");
        _bitmap.HasAlpha = false;
    }

    /// <summary>
    /// Replaces the top-left <paramref name="width"/> by <paramref name="height"/> pixels with
    /// <paramref name="pixels"/>, whose rows have no padding.
    /// </summary>
    public void Write(byte[] pixels, int width, int height)
    {
        int sourceRowBytes = width * BytesPerPixel;
        int targetRowBytes = _bitmap.RowBytes;
        nint address = _bitmap.LockPixels();

        try
        {
            for (int rowIndex = 0; rowIndex < height; rowIndex++)
            {
                Marshal.Copy(pixels, rowIndex * sourceRowBytes, address + ((nint)rowIndex * targetRowBytes), sourceRowBytes);
            }
        }
        finally
        {
            _bitmap.UnlockPixels();
        }
    }

    /// <summary>
    /// Draws the top-left <paramref name="width"/> by <paramref name="height"/> pixels over
    /// <paramref name="destination"/>, given in device pixels. The canvas of the view draws images without smoothing,
    /// so the bitmap is drawn on the Android canvas under it.
    /// </summary>
    public void Draw(Microsoft.Maui.Graphics.ICanvas canvas, int width, int height, Microsoft.Maui.Graphics.RectF destination)
    {
        if (canvas is not Microsoft.Maui.Graphics.ScalingCanvas { ParentCanvas: PlatformCanvas platformCanvas })
        {
            throw new NotSupportedException("The canvas is not the one of a graphics view.");
        }

        using Rect sourceRect = new(0, 0, width, height);
        using RectF destinationRect = new(destination.Left, destination.Top, destination.Right, destination.Bottom);

        platformCanvas.Canvas.DrawBitmap(_bitmap, sourceRect, destinationRect, SmoothPaint);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _bitmap.Recycle();
        _bitmap.Dispose();
    }
}
