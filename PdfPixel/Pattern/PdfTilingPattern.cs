using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Resources;
using PdfPixel.Streams;
using PdfPixel.Transparency;

namespace PdfPixel.Pattern;

/// <summary>
/// Represents a parsed tiling (/PatternType 1) pattern.
/// </summary>
public sealed class PdfTilingPattern : PdfPattern
{
    internal PdfTilingPattern(
        in PdfReference sourceReference,
        PdfObjectStream sourceStream,
        PdfResourceNode? resources,
        in PdfRectangle boundingBox,
        float xStep,
        float yStep,
        PdfTilingPaintType? paintType,
        PdfTilingType? tilingType,
        in PdfMatrix matrix)
        : base(matrix, PdfPatternType.Tiling)
    {
        SourceReference = sourceReference;
        SourceStream = sourceStream;
        Resources = resources;
        BoundingBox = boundingBox;
        XStep = xStep;
        YStep = yStep;
        PaintType = paintType;
        TilingType = tilingType;
    }

    /// <summary>
    /// Reference of the pattern stream object, under which the recorded cell is cached. A tiling pattern
    /// is a stream, so it is always an indirect object.
    /// </summary>
    public PdfReference SourceReference { get; }

    /// <summary>
    /// The pattern's content stream, holding the operators that paint one cell.
    /// </summary>
    public PdfObjectStream SourceStream { get; }

    /// <summary>
    /// The pattern's own /Resources, which the cell's content stream resolves its names against, or
    /// null when the pattern declares none.
    /// </summary>
    internal PdfResourceNode? Resources { get; }

    /// <summary>
    /// Gets the bounding box of the pattern cell.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    /// Gets the horizontal spacing between pattern cells.
    /// </summary>
    public float XStep { get; }

    /// <summary>
    /// Gets the vertical spacing between pattern cells.
    /// </summary>
    public float YStep { get; }

    /// <summary>
    /// Gets the paint type (colored or uncolored), or null when /PaintType is absent or not a defined value.
    /// </summary>
    public PdfTilingPaintType? PaintType { get; }

    /// <summary>
    /// Gets the tiling type (spacing and distortion rules), or null when /TilingType is absent or not a defined value.
    /// </summary>
    public PdfTilingType? TilingType { get; }

    /// <summary>
    /// The recorded cell, or null until one has been recorded.
    /// </summary>
    internal PdfCommandRecorder? CellRecording { get; set; }
}
