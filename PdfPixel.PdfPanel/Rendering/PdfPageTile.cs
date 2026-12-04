using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Annotations;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// One square tile of a page on the tile grid of a scale and tile size: the host's target it was drawn on and the
/// settings it was rasterized with, empty until it is rasterized.
/// </summary>
internal sealed class PdfPageTile
{
    /// <summary>
    /// Initializes an empty tile at <paramref name="gridPoint"/> of the tile grid of <paramref name="scale"/> and
    /// <paramref name="tileSize"/>.
    /// </summary>
    public PdfPageTile(float scale, int tileSize, in PdfIntegerPoint gridPoint)
    {
        Scale = scale;
        TileSize = tileSize;
        GridPoint = gridPoint;

        float tileContentSize = tileSize / scale;
        Destination = PdfRectangle.FromLocationAndSize(gridPoint.X * tileContentSize, gridPoint.Y * tileContentSize, tileContentSize, tileContentSize);
    }

    /// <summary>
    /// Gets the scale the tile is rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Gets the edge length of the tile in device pixels.
    /// </summary>
    public int TileSize { get; }

    /// <summary>
    /// Gets the column and row of the tile on its grid.
    /// </summary>
    public PdfIntegerPoint GridPoint { get; }

    /// <summary>
    /// Gets the part of the page the whole tile covers, in content coordinates; it reaches past the page at its edges.
    /// </summary>
    public PdfRectangle Destination { get; }

    /// <summary>
    /// Gets whether the tile was rasterized.
    /// </summary>
    public bool IsRasterized => Target != null;

    /// <summary>
    /// Gets the host's target the tile was drawn on, or <see langword="null"/> while it is empty.
    /// </summary>
    public IPdfPanelRasterTarget? Target { get; private set; }

    /// <summary>
    /// Gets whether the tile was rasterized with antialiasing, or <see langword="null"/> while it is empty.
    /// </summary>
    public bool? Antialias { get; private set; }

    /// <summary>
    /// Gets the optional content states the tile was rasterized with, or <see langword="null"/> while it is empty.
    /// </summary>
    public PdfOptionalContentStates? OptionalContentStates { get; private set; }

    /// <summary>
    /// Gets the states the annotations of the tile were rasterized in, or <see langword="null"/> while it is empty.
    /// </summary>
    public PdfAnnotationStates? AnnotationStates { get; private set; }

    /// <summary>
    /// Returns whether the tile lies on the tile grid of <paramref name="scale"/> and <paramref name="tileSize"/>.
    /// </summary>
    public bool IsOnGrid(float scale, int tileSize) => Scale == scale && TileSize == tileSize;

    /// <summary>
    /// Returns whether the tile must be rasterized for <paramref name="antialias"/>,
    /// <paramref name="optionalContentStates"/> and <paramref name="annotationStates"/>: it is empty, was rasterized
    /// with another antialiasing or other optional content states, or covers an annotation of
    /// <paramref name="page"/> whose state differs.
    /// </summary>
    public bool IsOutOfDate(bool antialias, PdfOptionalContentStates optionalContentStates, PdfAnnotationStates annotationStates, PdfPanelPage page)
    {
        if (Antialias != antialias || OptionalContentStates != optionalContentStates || AnnotationStates == null)
        {
            return true;
        }

        foreach (PdfRectangle region in page.GetChangedAnnotationRegions(AnnotationStates, annotationStates))
        {
            PdfRectangle overlap = PdfRectangle.Intersect(Destination, region);

            if (overlap.Width > 0 && overlap.Height > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Records that the tile was drawn on <paramref name="target"/> with <paramref name="antialias"/>,
    /// <paramref name="optionalContentStates"/> and <paramref name="annotationStates"/>.
    /// </summary>
    public void SetRasterized(IPdfPanelRasterTarget target, bool antialias, PdfOptionalContentStates optionalContentStates, PdfAnnotationStates annotationStates)
    {
        Target = target ?? throw new ArgumentNullException(nameof(target));
        Antialias = antialias;
        OptionalContentStates = optionalContentStates ?? throw new ArgumentNullException(nameof(optionalContentStates));
        AnnotationStates = annotationStates ?? throw new ArgumentNullException(nameof(annotationStates));
    }
}
