using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;

namespace PdfPixel.Commands;

/// <summary>
/// A transparency group an element is painted with: a recording drawn as a group, optionally tiled.
/// </summary>
public sealed class PdfGroupSource
{
    /// <summary>
    /// Initializes the source with the recording drawn as the group, the group it is drawn as, the area it is limited to
    /// and its tiling.
    /// </summary>
    /// <param name="recording">The recording drawn as the group, with its matrix and tint.</param>
    /// <param name="group">The group the recording is drawn as.</param>
    /// <param name="bounds">The area the group is limited to, in the space the source is painted in, or <see langword="null"/> when it is not limited.</param>
    /// <param name="tiling">How the recording repeats, or <see langword="null"/> when it is drawn once.</param>
    /// <param name="spotColorSpaces">The spaces naming spot colorants that the group's resources declare, or empty when the group has no resources of its own.</param>
    public PdfGroupSource(
        DrawRecordingCommand recording,
        PdfTransparencyGroupContext group,
        PdfRectangle? bounds,
        PdfTiling? tiling,
        IReadOnlyList<PdfSpotColorSpace> spotColorSpaces)
    {
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        SpotColorSpaces = spotColorSpaces ?? throw new ArgumentNullException(nameof(spotColorSpaces));
        Tiling = tiling;

        PdfOverprintCollector overprint = new();
        overprint.AddRecording(recording);
        UsesOverprint = overprint.UsesOverprint;

        Bounds = bounds;

        if (tiling == null)
        {
            PdfRectangle? contentBounds = recording.Recorder.GetBounds();

            if (contentBounds != null)
            {
                Bounds = PaintBounds.Intersect(bounds, recording.Matrix.MapRect(contentBounds.Value));
            }

            SingleElement = recording.Recorder.GetSingleElement();
        }
    }

    /// <summary>
    /// Gets the recording drawn as the group, with its matrix and tint.
    /// </summary>
    public DrawRecordingCommand Recording { get; }

    /// <summary>
    /// Gets the group the recording is drawn as.
    /// </summary>
    public PdfTransparencyGroupContext Group { get; }

    /// <summary>
    /// Gets the area the group's content paints within the area it is limited to, in the space the source is painted in,
    /// or <see langword="null"/> when it is not bounded.
    /// </summary>
    public PdfRectangle? Bounds { get; }

    /// <summary>
    /// Gets the only elementary object the group's content paints, or <see langword="null"/> when it paints none or
    /// several, or repeats.
    /// </summary>
    public IPaintCommand? SingleElement { get; }

    /// <summary>
    /// Gets the spaces naming spot colorants that the group's resources declare, painted or not, with their default color
    /// spaces (ISO 32000-2 11.7.3).
    /// </summary>
    public IReadOnlyList<PdfSpotColorSpace> SpotColorSpaces { get; }

    /// <summary>
    /// Gets whether any of the group's content paints with overprint, its tint included.
    /// </summary>
    public bool UsesOverprint { get; }

    /// <summary>
    /// Gets how the recording repeats, or <see langword="null"/> when it is drawn once.
    /// </summary>
    public PdfTiling? Tiling { get; }

    /// <inheritdoc />
    public override string ToString()
        => $"group{((Group.Isolated) ? " isolated" : string.Empty)}{((Group.Knockout) ? " knockout" : string.Empty)}{((Tiling != null) ? " tiled" : string.Empty)}";
}
