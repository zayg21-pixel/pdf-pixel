using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// The content of a tiling pattern (ISO 32000-2 8.7.3): the recorded cell, the group it is drawn through, positioned for
/// the object, and how it repeats.
/// </summary>
public sealed class PdfTilingPatternContent : PdfPatternContent, IPdfGroupContent
{
    private static readonly PdfTransparencyGroupContext CellGroup = new(null, isolated: false, knockout: false);

    private PdfTilingPatternContent(PdfCommandRecorder recording, PdfGroup group, PdfTiling tiling)
    {
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        Tiling = tiling ?? throw new ArgumentNullException(nameof(tiling));
    }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds => null;

    /// <summary>
    /// Gets how the cell repeats.
    /// </summary>
    public PdfTiling Tiling { get; }

    /// <summary>
    /// Returns the content of a tiling pattern whose cell <paramref name="recording"/> repeats over
    /// <paramref name="boundingBox"/> by <paramref name="xStep"/> and <paramref name="yStep"/>.
    /// </summary>
    /// <param name="recording">The recorded cell.</param>
    /// <param name="group">The group the cell is drawn through.</param>
    /// <param name="boundingBox">The bounding box of the cell, in pattern space.</param>
    /// <param name="xStep">The horizontal spacing of the cells, in pattern space.</param>
    /// <param name="yStep">The vertical spacing of the cells, in pattern space.</param>
    internal static PdfTilingPatternContent FromTiling(PdfCommandRecorder recording, PdfGroup group, in PdfRectangle boundingBox, float xStep, float yStep)
        => new(recording, group, new PdfTiling(boundingBox, xStep, yStep));

    /// <summary>
    /// Returns the content of <paramref name="pattern"/> for an object painted in <paramref name="state"/>: its recorded
    /// cell repeated by its bounding box and steps, or <see langword="null"/> when no cell can be recorded.
    /// </summary>
    internal static PdfTilingPatternContent? FromPattern(PdfTilingPattern pattern, PdfGraphicsState state)
    {
        PdfCommandRecorder? tileRecorder = pattern.CellRecording;

        if (tileRecorder == null)
        {
            // Anything already under way is suppressed wherever the cell reaches it again, which makes
            // the recording specific to this use; only a cell reached with nothing else in flight holds
            // for every other use of the pattern.
            bool reachedAtTopLevel = state.RecursionGuard.Count == 0;

            tileRecorder = TilingPatternCellRenderer.RenderTilingCell(pattern, state);

            if (tileRecorder != null && reachedAtTopLevel)
            {
                pattern.CellRecording = tileRecorder;
            }
        }

        if (tileRecorder == null)
        {
            return null;
        }

        bool uncolored = pattern.PaintType == PdfTilingPaintType.Uncolored;
        PdfGroup group = new(isRoot: false, pattern.Matrix, pattern.Resources, CellGroup, bounds: null, uncolored);

        return FromTiling(tileRecorder, group, pattern.BoundingBox, pattern.XStep, pattern.YStep);
    }

    /// <inheritdoc />
    public override string ToString() => $"tiling pattern {Group}";
}
