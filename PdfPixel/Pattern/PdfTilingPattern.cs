using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Resources;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Pattern;

/// <summary>
/// A tiling pattern (ISO 32000-2 8.7.3): its recorded cell, the group the cell is drawn through, and how the cell
/// repeats.
/// </summary>
public sealed class PdfTilingPattern : PdfPattern, IPdfGroupContent
{
    private static readonly PdfTransparencyGroupContext CellGroup = new(null, isolated: false, knockout: false);

    /// <summary>
    /// Initializes the pattern repeating <paramref name="recording"/>.
    /// </summary>
    /// <param name="recording">The recorded commands of one cell.</param>
    /// <param name="tiling">How the cell repeats.</param>
    /// <param name="paintType">
    /// Whether the cell keeps its own colors or is painted in the color of the paint holding the pattern.
    /// </param>
    /// <param name="matrix">
    /// The matrix from the cell's space into the space of the page, recording or layer the pattern is painted in. The
    /// current matrix does not move the pattern.
    /// </param>
    public PdfTilingPattern(PdfCommandRecorder recording, PdfTiling tiling, PdfTilingPaintType paintType, in PdfMatrix matrix)
        : this(
            recording ?? throw new ArgumentNullException(nameof(recording)),
            resources: null,
            tiling ?? throw new ArgumentNullException(nameof(tiling)),
            paintType,
            PdfTilingType.ConstantSpacing,
            matrix)
    {
    }

    internal PdfTilingPattern(
        PdfCommandRecorder recording,
        PdfResourceNode? resources,
        PdfTiling tiling,
        PdfTilingPaintType? paintType,
        PdfTilingType? tilingType,
        in PdfMatrix matrix)
        : base(matrix, PdfPatternType.Tiling)
    {
        bool uncolored = paintType == PdfTilingPaintType.Uncolored;

        Recording = recording;
        Group = new PdfGroup(isRoot: false, matrix, resources, CellGroup, bounds: null, uncolored);
        TransparencyGroup = CellGroup;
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
