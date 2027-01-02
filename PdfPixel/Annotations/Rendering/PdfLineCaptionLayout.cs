using PdfPixel.Geometry;
using PdfPixel.Text.Layout;

namespace PdfPixel.Annotations.Rendering;

/// <summary>
/// The caption of a line, shaped and placed in the coordinates of the line.
/// </summary>
internal readonly struct PdfLineCaptionLayout
{
    public PdfLineCaptionLayout(PdfTextLayout text, in PdfMatrix lineMatrix, in PdfPoint origin, in PdfRectangle area)
    {
        Text = text;
        LineMatrix = lineMatrix;
        Origin = origin;
        Area = area;
    }

    public PdfTextLayout Text { get; }

    /// <summary>
    /// The matrix from the coordinates of the line to the page, as created by
    /// <see cref="PdfAnnotationGeometry.CreateLineMatrix"/>.
    /// </summary>
    public PdfMatrix LineMatrix { get; }

    /// <summary>
    /// The top-left corner of the caption text.
    /// </summary>
    public PdfPoint Origin { get; }

    /// <summary>
    /// The area the caption covers, which the line is kept clear of.
    /// </summary>
    public PdfRectangle Area { get; }
}
