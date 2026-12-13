using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Shading;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// The content a pattern paints an object with (ISO 32000-2 8.7): the recorded commands, the group they are drawn
/// through, positioned for the object, and how they repeat. The content composites with the paint of the object.
/// </summary>
public sealed class PdfPatternContent : IPdfGroupContent
{
    private static readonly PdfTransparencyGroupContext CellGroup = new(null, isolated: false, knockout: false);
    private static readonly PdfTransparencyGroupContext ShadingGroup = new(null, isolated: false, knockout: true);

    private PdfPatternContent(PdfPatternType patternType, PdfCommandRecorder recording, PdfGroup group, PdfTiling? tiling)
    {
        PatternType = patternType;
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        Tiling = tiling;

        if (tiling == null)
        {
            Bounds = PaintBounds.GetGroupBounds(recording, group);
        }
    }

    /// <summary>
    /// Gets the type of pattern the content paints.
    /// </summary>
    public PdfPatternType PatternType { get; }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }

    /// <summary>
    /// Gets how the commands repeat, or <see langword="null"/> when they are drawn once.
    /// </summary>
    public PdfTiling? Tiling { get; }

    /// <summary>
    /// Returns the content an object painted with <paramref name="pattern"/> in <paramref name="state"/> takes as its
    /// source (ISO 32000-2 8.7, 11.6.7), or <see langword="null"/> when the pattern paints nothing.
    /// </summary>
    /// <param name="pattern">The pattern the object is painted with.</param>
    /// <param name="state">Graphics state the object is painted in.</param>
    internal static PdfPatternContent? FromPattern(PdfPattern pattern, PdfGraphicsState state)
    {
        switch (pattern)
        {
            case PdfTilingPattern tilingPattern:
            {
                return FromTilingPattern(tilingPattern, state);
            }
            case PdfShadingPattern shadingPattern:
            {
                return FromShadingPattern(shadingPattern, state);
            }
            default:
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Returns the content of a tiling pattern whose cell <paramref name="recording"/> repeats over
    /// <paramref name="boundingBox"/> by <paramref name="xStep"/> and <paramref name="yStep"/>.
    /// </summary>
    /// <param name="recording">The recorded cell.</param>
    /// <param name="group">The group the cell is drawn through.</param>
    /// <param name="boundingBox">The bounding box of the cell, in pattern space.</param>
    /// <param name="xStep">The horizontal spacing of the cells, in pattern space.</param>
    /// <param name="yStep">The vertical spacing of the cells, in pattern space.</param>
    internal static PdfPatternContent FromTiling(PdfCommandRecorder recording, PdfGroup group, in PdfRectangle boundingBox, float xStep, float yStep)
        => new(PdfPatternType.Tiling, recording, group, new PdfTiling(boundingBox, xStep, yStep));

    /// <summary>
    /// Returns the content of <paramref name="pattern"/> for an object painted in <paramref name="state"/>: its recorded
    /// cell repeated by its bounding box and steps, or <see langword="null"/> when no cell can be recorded.
    /// </summary>
    private static PdfPatternContent? FromTilingPattern(PdfTilingPattern pattern, PdfGraphicsState state)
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

    /// <summary>
    /// Returns the content of <paramref name="pattern"/> for an object painted in <paramref name="state"/>: its shading,
    /// over its background, drawn once.
    /// </summary>
    private static PdfPatternContent FromShadingPattern(PdfShadingPattern pattern, PdfGraphicsState state)
    {
        PdfShading shading = pattern.Shading;
        PdfGraphicsState shadingState = state;

        if (pattern.ExtGState != null)
        {
            shadingState = state.Clone();
            pattern.ExtGState.ApplyToGraphicsState(shadingState);
        }

        PdfColorSpaceConverter colorSpace = shadingState.Host.Resources.ResolveColorSpace(shading.ColorSpaceReference) ?? PdfDeviceRgbColorSpaceConverter.Instance;

        PdfCommandRecorder recorder = new();

        if (shading.BoundingBox.HasValue)
        {
            PdfPathBuilder clipBuilder = new();
            clipBuilder.AddRect(shading.BoundingBox.Value);
            recorder.Process(new DrawPathCommand(clipBuilder.ToPath(), new PdfPaint(PdfPaintStyle.Clip)));
        }

        if (shading.Background != null && shading.BoundingBox.HasValue)
        {
            PdfPaint backgroundPaint = PdfPaintFactory.CreateBackgroundPaint(shadingState, colorSpace, shading.Background);

            PdfPathBuilder rectPath = new();
            rectPath.AddRect(shading.BoundingBox.Value);

            recorder.Process(new DrawPathCommand(rectPath.ToPath(), backgroundPaint));
        }

        PdfShadingContent content = shading.GetContent(colorSpace, shadingState);

        PdfColorSpaceConverter contentColorSpace = PdfShadingContent.GetColorSpace(colorSpace);
        PdfPaint shadingPaint = shadingState.FillPaint
            .WithColorSpace(contentColorSpace)
            .WithAlpha(1f)
            .WithBlendMode(PdfBlendMode.Normal);

        recorder.Process(new DrawShadingCommand(content, shadingPaint, shading.BoundingBox));

        PdfGroup group = new(isRoot: false, pattern.Matrix, shadingState.Host.Resources, ShadingGroup, bounds: null, uncolored: false);

        return new PdfPatternContent(PdfPatternType.Shading, recorder, group, tiling: null);
    }

    /// <inheritdoc />
    public override string ToString() => $"pattern {PatternType} {Group}";
}
