using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Transparency;

namespace PdfPixel.Pattern;

/// <summary>
/// A tiling pattern (ISO 32000-2 8.7.3): its recorded cell, the group the cell is drawn through, and how the cell
/// repeats.
/// </summary>
public sealed class PdfTilingPattern : PdfPattern, IPdfGroupContent
{
    internal PdfTilingPattern(
        PdfCommandRecorder recording,
        PdfGroup group,
        PdfTransparencyGroupContext transparencyGroup,
        PdfTiling tiling,
        PdfTilingPaintType? paintType,
        PdfTilingType? tilingType,
        in PdfMatrix matrix)
        : base(matrix, PdfPatternType.Tiling)
    {
        Recording = recording;
        Group = group;
        TransparencyGroup = transparencyGroup;
        Tiling = tiling;
        PaintType = paintType;
        TilingType = tilingType;
    }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <summary>
    /// Gets the transparency group the cell is drawn through, the one <see cref="Group"/> holds.
    /// </summary>
    public PdfTransparencyGroupContext TransparencyGroup { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds => null;

    /// <summary>
    /// Gets how the cell repeats: its bounding box and the spacing between cells.
    /// </summary>
    public PdfTiling Tiling { get; }

    /// <summary>
    /// Gets the paint type (colored or uncolored), or null when /PaintType is absent or not a defined value.
    /// </summary>
    public PdfTilingPaintType? PaintType { get; }

    /// <summary>
    /// Gets the tiling type (spacing and distortion rules), or null when /TilingType is absent or not a defined value.
    /// </summary>
    public PdfTilingType? TilingType { get; }

    /// <inheritdoc />
    public override string ToString() => $"tiling pattern {Group}";
}
