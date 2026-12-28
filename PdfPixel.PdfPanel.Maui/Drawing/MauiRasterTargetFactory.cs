using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Maui.Drawing;

/// <summary>
/// Hands out <see cref="MauiRasterTarget"/>s, drawn one at a time through one buffer of pixels.
/// </summary>
internal sealed class MauiRasterTargetFactory : IPdfPanelRasterTargetFactory
{
    private const int BytesPerPixel = 4;

    private readonly Action _targetDrawn;
    private byte[] _pixels = [];

    /// <summary>
    /// Initializes the factory, calling <paramref name="targetDrawn"/> each time one of its targets is drawn.
    /// </summary>
    public MauiRasterTargetFactory(Action targetDrawn) => _targetDrawn = targetDrawn;

    /// <inheritdoc />
    public IPdfPanelRasterTarget Rent(int width, int height) => new MauiRasterTarget(this, width, height);

    /// <inheritdoc />
    public void Release(IPdfPanelRasterTarget target)
    {
        if (target is not MauiRasterTarget mauiTarget)
        {
            throw new ArgumentException("The target was not rented from this factory.", nameof(target));
        }

        mauiTarget.Dispose();
    }

    /// <summary>
    /// Returns the length in bytes of <paramref name="width"/> by <paramref name="height"/> pixels.
    /// </summary>
    public static int GetLength(int width, int height) => width * height * BytesPerPixel;

    /// <summary>
    /// Returns the buffer the targets are drawn through, long enough for <paramref name="width"/> by
    /// <paramref name="height"/> pixels.
    /// </summary>
    public byte[] GetPixels(int width, int height)
    {
        int length = GetLength(width, height);

        if (_pixels.Length < length)
        {
            _pixels = new byte[length];
        }

        return _pixels;
    }

    /// <summary>
    /// Reports that a target shows new pixels.
    /// </summary>
    public void OnTargetDrawn() => _targetDrawn();
}
