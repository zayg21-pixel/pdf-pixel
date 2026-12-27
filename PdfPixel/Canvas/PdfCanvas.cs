using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Shading;
using System;

namespace PdfPixel.Canvas;

/// <summary>
/// Draws onto a command processor: a <see cref="PdfCommandRecorder"/> records what is drawn, a rasterizer draws it at once.
/// The origin is the top-left corner and y grows downwards.
/// </summary>
public sealed class PdfCanvas
{
    private readonly IPdfCommandProcessor _processor;

    /// <summary>
    /// Initializes a canvas over <paramref name="processor"/>.
    /// </summary>
    /// <param name="processor">The processor that receives what is drawn, in its current user space.</param>
    public PdfCanvas(IPdfCommandProcessor processor) => _processor = processor ?? throw new ArgumentNullException(nameof(processor));

    /// <summary>
    /// Saves the current matrix, clip and drawing state, restored by the matching <see cref="Restore"/>.
    /// </summary>
    public void Save() => _processor.Process(SaveStateCommand.Instance);

    /// <summary>
    /// Restores the state of the last <see cref="Save"/>.
    /// </summary>
    public void Restore() => _processor.Process(RestoreStateCommand.Instance);

    /// <summary>
    /// Concatenates <paramref name="matrix"/> onto the current matrix.
    /// </summary>
    /// <param name="matrix">The matrix applied before the current one.</param>
    public void Concat(in PdfMatrix matrix) => _processor.Process(new ConcatMatrixCommand(matrix));

    /// <summary>
    /// Fills or strokes <paramref name="path"/>, or adds it to the clip, as the style of <paramref name="paint"/> says.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="paint">The paint the path is drawn with.</param>
    public void DrawPath(PdfPath path, PdfPaint paint) => _processor.Process(new DrawPathCommand(path, paint));

    /// <summary>
    /// Draws <paramref name="image"/> upright, stretched over <paramref name="destination"/>.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="destination">The rectangle the image fills.</param>
    /// <param name="paint">The paint the image is drawn with.</param>
    public void DrawImage(PdfCanvasImage image, in PdfRectangle destination, PdfPaint paint)
    {
        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }

        DrawImage(image.Image, destination, paint);
    }

    /// <summary>
    /// Draws <paramref name="image"/> upright, stretched over <paramref name="destination"/>. A stencil mask is painted in
    /// the color of <paramref name="paint"/>; any other image keeps its own colors.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="destination">The rectangle the image fills.</param>
    /// <param name="paint">The paint the image is drawn with, whose rendering intent is used, not that of the image.</param>
    public void DrawImage(IPdfImage image, in PdfRectangle destination, PdfPaint paint)
    {
        DrawImageCommand command = new(image, paint);

        // An image command fills the unit square, its first row at y = 1.
        PdfMatrix placement = PdfMatrix.CreateScaleTranslation(destination.Width, -destination.Height, destination.Left, destination.Bottom);

        Save();
        Concat(placement);
        _processor.Process(command);
        Restore();
    }

    /// <summary>
    /// Paints <paramref name="shading"/> wherever the clip allows, within its bounding box.
    /// </summary>
    /// <param name="shading">The shading.</param>
    /// <param name="paint">The paint the shading is drawn with, in the color space of <paramref name="shading"/>.</param>
    public void DrawShading(PdfShading shading, PdfPaint paint) => _processor.Process(new DrawShadingCommand(shading, paint));

    /// <summary>
    /// Draws <paramref name="recording"/>, inside a save and restore.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    public void DrawRecording(PdfCommandRecorder recording) => _processor.Process(new DrawGroupCommand(recording));
}
