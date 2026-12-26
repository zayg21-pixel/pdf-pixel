using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Shading;
using PdfPixel.Text;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Builds a <see cref="PdfCommandRecorder"/> from drawing calls.
/// </summary>
public sealed class PdfCommandRecordingBuilder
{
    private PdfCommandRecorder _recorder = new();

    /// <summary>
    /// Records saving the current matrix, clip and drawing state, restored by the matching <see cref="Restore"/>.
    /// </summary>
    public void Save() => _recorder.Process(SaveStateCommand.Instance);

    /// <summary>
    /// Records restoring the state of the last <see cref="Save"/>.
    /// </summary>
    public void Restore() => _recorder.Process(RestoreStateCommand.Instance);

    /// <summary>
    /// Records concatenating <paramref name="matrix"/> onto the current matrix.
    /// </summary>
    /// <param name="matrix">The matrix applied before the current one.</param>
    public void Concat(in PdfMatrix matrix) => _recorder.Process(new ConcatMatrixCommand(matrix));

    /// <summary>
    /// Records filling or stroking <paramref name="path"/>, or adding it to the clip, as the style of
    /// <paramref name="paint"/> says.
    /// </summary>
    /// <param name="path">The path, in current user space.</param>
    /// <param name="paint">The paint the path is drawn with.</param>
    public void DrawPath(PdfPath path, PdfPaint paint) => _recorder.Process(new DrawPathCommand(path, paint));

    /// <summary>
    /// Records filling or stroking shaped <paramref name="glyphs"/>, or adding their outlines to the clip, as the style
    /// of <paramref name="paint"/> says.
    /// </summary>
    /// <param name="glyphs">The shaped glyphs, in text space.</param>
    /// <param name="matrix">The matrix from text space to current user space.</param>
    /// <param name="paint">The paint the glyphs are drawn with.</param>
    public void DrawText(in ReadOnlyMemory<ShapedGlyph> glyphs, in PdfMatrix matrix, PdfPaint paint)
        => _recorder.Process(new DrawShapedTextCommand(matrix, glyphs, paint));

    /// <summary>
    /// Records drawing <paramref name="image"/> over the unit square of current user space, its first row at y = 1. A
    /// stencil mask is painted in the color of <paramref name="paint"/>; any other image keeps its own colors.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="paint">The paint the image is drawn with, whose rendering intent is used, not that of the image.</param>
    public void DrawImage(IPdfImage image, PdfPaint paint) => _recorder.Process(new DrawImageCommand(image, paint));

    /// <summary>
    /// Records painting <paramref name="shading"/> wherever the clip allows, within its bounding box.
    /// </summary>
    /// <param name="shading">The shading, in current user space.</param>
    /// <param name="paint">The paint the shading is drawn with, in the color space of <paramref name="shading"/>.</param>
    public void DrawShading(PdfShading shading, PdfPaint paint) => _recorder.Process(new DrawShadingCommand(shading, paint));

    /// <summary>
    /// Records drawing <paramref name="recording"/> in current user space, inside a save and restore.
    /// </summary>
    /// <param name="recording">The recorded commands.</param>
    public void DrawRecording(PdfCommandRecorder recording) => _recorder.Process(new DrawGroupCommand(recording));

    /// <summary>
    /// Returns what was recorded and leaves this builder empty.
    /// </summary>
    public PdfCommandRecorder Build()
    {
        PdfCommandRecorder recording = _recorder;
        _recorder = new PdfCommandRecorder();

        return recording;
    }
}
