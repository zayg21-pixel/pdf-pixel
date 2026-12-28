using PdfPixel.Color;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Canvas;

/// <summary>
/// An image an application creates with a <see cref="PdfCanvas"/>: an image file, whose data it owns, or samples in
/// memory. It is kept until nothing draws it any more, recordings included, and disposed before the
/// <see cref="PdfCanvasResources"/> of that canvas; every canvas with the same resources can draw it.
/// </summary>
public sealed class PdfCanvasImage : IPdfImage, IDisposable
{
    private readonly PdfMemoryBlockStream? _file;

    internal PdfCanvasImage(PdfImageDecoder decoder, PdfMemoryBlockStream? file, PdfImageInterpolation interpolation, PdfImageMaskKind maskKind, int[]? colorKeyMask = null)
    {
        _file = file;
        Decoder = decoder;
        Interpolation = interpolation;
        MaskKind = maskKind;
        ColorKeyMask = colorKeyMask;
    }

    /// <inheritdoc />
    public PdfImageDecoder Decoder { get; }

    /// <inheritdoc />
    public PdfImageInterpolation Interpolation { get; }

    /// <inheritdoc />
    public PdfRenderingIntent? RenderingIntent => null;

    /// <inheritdoc />
    public PdfImageMaskKind MaskKind { get; }

    /// <inheritdoc />
    public IPdfImage? MaskImage => null;

    /// <inheritdoc />
    public int[]? ColorKeyMask { get; }

    /// <inheritdoc />
    public PdfColor? Matte => null;

    /// <inheritdoc />
    public override string ToString() => $"{Decoder.Width}x{Decoder.Height} image";

    /// <summary>
    /// Closes the file the image is loaded from; the image can no longer be drawn.
    /// </summary>
    public void Dispose() => _file?.Dispose();
}
