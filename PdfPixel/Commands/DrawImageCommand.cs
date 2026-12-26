using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Draws an image with the fill paint it was drawn with.
/// </summary>
public sealed class DrawImageCommand : PdfCommand, IPaintCommand
{
    private static readonly PdfRectangle UnitSquare = new(0, 0, 1, 1);

    /// <summary>
    /// Initializes a command drawing <paramref name="image"/> over the unit square of user space, its first row at y = 1.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="paint">The paint the image is drawn with.</param>
    public DrawImageCommand(IPdfImage image, PdfPaint paint)
    {
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Paint = paint ?? throw new ArgumentNullException(nameof(paint));
    }

    /// <summary>
    /// Gets the image, which holds its decoder and its masks.
    /// </summary>
    public IPdfImage Image { get; }

    /// <inheritdoc />
    public PdfPaint Paint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds => UnitSquare;

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawImage;

    /// <inheritdoc />
    public override string ToString() => $"{nameof(DrawImageCommand)} {Image}";
}
