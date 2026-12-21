using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Shading;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Paints a shading wherever the clip allows (the sh operator, ISO 32000-2 8.7.4.2), within its bounding box, with the
/// paint in effect where it is used.
/// </summary>
public sealed class DrawShadingCommand : PdfCommand, IPaintCommand
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DrawShadingCommand"/> class.
    /// </summary>
    /// <param name="shading">The shading, in current user space.</param>
    /// <param name="paint">Paint captured where the shading is used, in the color space of <paramref name="shading"/>.</param>
    public DrawShadingCommand(PdfShading shading, PdfPaint paint)
    {
        Shading = shading ?? throw new ArgumentNullException(nameof(shading));
        Paint = paint ?? throw new ArgumentNullException(nameof(paint));
    }

    /// <summary>
    /// Gets the shading this command paints.
    /// </summary>
    public PdfShading Shading { get; }

    /// <summary>
    /// Paint the shading is drawn with.
    /// </summary>
    public PdfPaint Paint { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds => Shading.Bounds;

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawShading;

    /// <inheritdoc />
    public override string ToString() => $"{nameof(DrawShadingCommand)} {Shading.ShadingType}";
}
